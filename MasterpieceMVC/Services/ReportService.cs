using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// Specialist follow-up reports after a completed session.
// A draft is kept for its specialist only. Once the report is submitted it is the family's record: it cannot be
// changed. Families of the child read it; other specialists never do.
public class ReportService(ApplicationDbContext db, NotificationService notices)
{
    public record Result(int Status, string? Message)
    {
        public static readonly Result Ok = new(200, null);
        public static Result Bad(string m) => new(400, m);
    }

    // Extra fields the report form sends (kept in Report.DataJson).
    private static readonly string[] ExtraFields =
    [
        "specialistNote", "areasDiscussed", "homeActivities", "nextSteps", "consultationDate", "consultationType",
        "reportDate", "specialistInitials", "consultationId"
    ];

    public static string ReportClientId(Booking b) => "report_" + b.ClientId;

    public IQueryable<Report> Query() => db.Reports
        .Include(r => r.ReportRecommendations)
        .Include(r => r.Booking).ThenInclude(b => b.Child)
        .Include(r => r.Booking).ThenInclude(b => b.Specialist).ThenInclude(s => s.User)
        .Include(r => r.Booking).ThenInclude(b => b.Specialist).ThenInclude(s => s.Specialty);

    private static string? Str(JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static List<string>? Lines(JsonNode? node)
    {
        if (node is JsonValue v && v.TryGetValue<string>(out var text))
            return text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        if (node is not JsonArray list) return [];
        var result = new List<string>();
        foreach (var item in list)
        {
            if (item is not JsonValue iv || !iv.TryGetValue<string>(out var s)) return null;
            if (s.Trim().Length > 0) result.Add(s.Trim());
        }
        return result;
    }

    public static JsonObject ToClient(Report r, bool full)
    {
        var b = r.Booking;
        var result = full ? SpecialistDirectory.ParseObject(r.DataJson) : new JsonObject();
        result["id"] = ReportClientId(b);
        result["bookingId"] = b.ClientId;
        result["childId"] = b.Child.ClientId;
        result["specialistId"] = b.Specialist.ClientId;
        result["specialistName"] = b.Specialist.User.FullName;
        result["specialty"] = b.Specialist.Specialty.NameEn;
        result["status"] = r.Status;
        result["submittedAt"] = r.SubmittedAt?.ToString("o");
        if (!full) return result;   // administrators: counts and dates only, never the content
        result["childName"] = b.Child.Name;
        result["summary"] = r.Summary;
        result["observations"] = new JsonArray((r.Observations ?? "").Split('\n').Where(l => l.Length > 0).Select(l => (JsonNode)l).ToArray());
        result["recommendations"] = new JsonArray(r.ReportRecommendations.OrderBy(x => x.OrderNo).Select(x => (JsonNode)x.Text).ToArray());
        result["followUp"] = r.FollowUpPlan ?? "";
        result["isDemo"] = false;
        return result;
    }

    public async Task FillAsync(Dictionary<string, string?> data, IQueryable<Report> visible, bool full)
    {
        var list = await visible.AsNoTracking().OrderBy(r => r.SubmittedAt).ToListAsync();
        data["rafiqSpecialistReports"] = new JsonArray(list.Select(r => (JsonNode)ToClient(r, full)).ToArray()).ToJsonString();
    }

    // The specialist's own unfinished report: nobody else sees it, and no part of it is required yet.
    public async Task<Result> SaveDraftAsync(Specialist me, JsonObject input)
    {
        input["status"] = "draft";
        return await SaveAsync(me, input, send: false);
    }

    public Task<Result> SubmitAsync(Specialist me, JsonObject input) => SaveAsync(me, input, send: true);

    private async Task<Result> SaveAsync(Specialist me, JsonObject input, bool send)
    {
        var booking = await db.Bookings.Include(b => b.Report).Include(b => b.Child).FirstOrDefaultAsync(b => b.ClientId == Str(input, "bookingId"));
        if (booking == null || booking.SpecialistId != me.SpecialistId) return new Result(403, "Not allowed.");
        if (booking.Status != BookingService.Completed) return Result.Bad("A report can be written after the session is marked completed.");
        if (booking.Report is { Status: "submitted" }) return Result.Bad("This report was already sent to the family and cannot be changed.");
        if (send && Str(input, "status") != "submitted") return Result.Bad("The report could not be read.");

        var summary = Str(input, "summary")?.Trim() ?? "";
        if (summary.Length > 3000 || (send && summary.Length == 0)) return Result.Bad("Write a summary (up to 3000 characters).");
        var observations = Lines(input["observations"]);
        var recommendations = Lines(input["recommendations"]);
        if (observations == null || recommendations == null) return Result.Bad("The report could not be read.");
        if (observations.Count > 30 || recommendations.Count > 30 || observations.Concat(recommendations).Any(l => l.Length > 1000))
            return Result.Bad("Keep observations and recommendations to 30 lines of up to 1000 characters.");
        if (send && recommendations.Count == 0) return Result.Bad("Add at least one recommendation for the family.");
        var followUp = Str(input, "followUp")?.Trim() ?? "";
        if (followUp.Length > 2000) return Result.Bad("The follow-up plan is too long.");

        var extra = new JsonObject();
        foreach (var key in ExtraFields)
            if (input[key] != null) extra[key] = input[key]!.DeepClone();
        if (extra.ToJsonString().Length > 20_000) return Result.Bad("The report is too long.");

        var report = booking.Report;
        if (report == null) { report = new Report { BookingId = booking.BookingId }; db.Reports.Add(report); }
        report.Summary = summary;
        report.Observations = string.Join('\n', observations);
        report.FollowUpPlan = followUp.Length == 0 ? null : followUp;
        report.DataJson = extra.ToJsonString();
        report.Status = send ? "submitted" : "draft";
        report.SubmittedAt = send ? DateTime.UtcNow : null;
        db.ReportRecommendations.RemoveRange(db.ReportRecommendations.Where(r => r.ReportId == report.ReportId && report.ReportId != 0));
        for (var i = 0; i < recommendations.Count; i++)
            report.ReportRecommendations.Add(new ReportRecommendation { OrderNo = i + 1, Text = recommendations[i] });
        await db.SaveChangesAsync();
        if (!send) return Result.Ok;
        await notices.ForChildAsync(booking.Child, "report", "Your specialist’s report is ready",
            "Read the summary and recommendations, then mark what you tried at home.", "Bookings", me.UserId);
        return Result.Ok;
    }
}
