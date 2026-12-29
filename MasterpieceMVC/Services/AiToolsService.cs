using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services;

// Three AI tools around a session, through AiAssistantService.AskJsonAsync (Groq or Ollama):
//   1. Before:  questions a family can ask the specialist (from the booking reason, the child's age, the
//               specialty and the milestones marked "not yet"). The family edits them and saves them for the specialist.
//   2. During:  the specialist's quick notes become a draft report (summary, observations, recommendations,
//               follow-up). Nothing is saved: the specialist reviews the fields and submits the report as before.
//   3. After:   a submitted report explained to the family in plain words. Saved with the report, once per language.
// The server checks who may open the booking or report before any model is asked. Only the child's first name
// and age go to the model with the text being worked on; never family names, e-mails or other records.
public class AiToolsService(
    ApplicationDbContext db,
    FamilyService families,
    BookingService bookings,
    ReportService reports,
    AiAssistantService assistant,
    IMemoryCache cache,
    ILogger<AiToolsService> logger)
{
    public const int DailyUses = 20;            // per person per day, for the three tools together
    public const int MaxNotes = 3000, MaxQuestions = 1500;

    public record Outcome(int Status, string? Error, JsonObject? Body = null)
    {
        public static Outcome Bad(string message) => new(400, message);
        public static readonly Outcome Forbidden = new(403, "Not allowed.");
        public static readonly Outcome Busy = new(429, "You have used the AI tools " + DailyUses + " times today. Try again tomorrow.");
        public static readonly Outcome Offline = new(503, "Rafiq's AI is not available right now. Please try again in a moment.");
    }

    private static readonly string[] Open = [BookingService.Requested, BookingService.Confirmed, BookingService.Proposed];

    // ================= 1. Questions before the session (parent) =================

    public async Task<Outcome> SessionQuestionsAsync(ApplicationUser me, string? bookingId, string? lang, CancellationToken ct)
    {
        var b = await bookings.Query().FirstOrDefaultAsync(x => x.ClientId == bookingId, ct);
        if (b == null) return new Outcome(404, "This appointment was not found. Reload the page.");
        if (!await families.CanAccessChildAsync(b.ChildId, me.Id)) return Outcome.Forbidden;
        if (!Open.Contains(b.Status)) return Outcome.Bad("Questions can be prepared for upcoming appointments only.");
        if (!Use(me.Id)) return Outcome.Busy;

        var arabic = lang == "ar";
        var notYet = await db.ChildMilestones.AsNoTracking()
            .Where(m => m.ChildId == b.ChildId && m.Status == "not_yet" && !m.Milestone.IsHidden)
            .OrderBy(m => m.Milestone.AgeMonths).Select(m => arabic ? m.Milestone.TextAr : m.Milestone.TextEn).Take(6).ToListAsync(ct);
        var specialty = arabic ? b.Specialist.Specialty.NameAr : b.Specialist.Specialty.NameEn;
        var reason = Clip(b.Reason, 800);
        if (reason.Length == 0) reason = "(not written)";

        var system = $"""
            You help a family prepare for a session with a child development specialist on RAFIQ (Jordan).
            Write {(arabic ? "in simple Arabic that a Jordanian family understands" : "in simple English")}. Plain text, no Markdown.
            Give 3 to 5 short, specific questions the family can ask THIS specialist, based only on the details given.
            Then give 2 or 3 short things to bring or prepare (for example a short video of the child, earlier reports).
            You are writing for the child's parents. {Address(b.Child, arabic)}
            Do not diagnose, do not name conditions the family did not mention, and do not give medical advice.
            {Knowledge(await assistant.KnowledgeAsync("parent"))}
            """;
        var user = $"""
            Child: {AiAssistantService.FirstName(b.Child)}, {Age(b.Child, arabic)}.
            Specialist: {specialty}. Session: {b.ConsultationType}.
            The family's reason for booking: {reason}
            Milestones the family marked "not yet": {(notYet.Count > 0 ? string.Join("; ", notYet) : "(none marked)")}
            """;
        var schema = Schema(("questions", true, 5), ("bring", true, 3));
        var (json, model) = await assistant.AskJsonAsync(system, user, schema, 500, ct);
        var questions = List(json?["questions"], 5, 300);
        var bring = List(json?["bring"], 3, 200);
        if (questions.Count == 0)
        {
            // Built-in questions when no model answered, so the button always helps.
            questions = arabic
                ? ["شو الأشياء اللي لازم ننتبه إلها بعمر " + AiAssistantService.FirstName(b.Child) + "؟", "كيف بنعرف إذا التطور طبيعي أو بده متابعة؟", "شو تمارين بسيطة منقدر نعملها بالبيت؟", "متى لازم نرجع للجلسة الجاية؟"]
                : ["What should we watch for at " + AiAssistantService.FirstName(b.Child) + "'s age?", "How can we tell if this is typical or needs follow-up?", "Which simple exercises can we do at home?", "When should we book the next session?"];
            bring = arabic ? ["فيديو قصير للطفل بموقف عادي", "أي تقارير أو فحوصات سابقة"] : ["A short video of your child in an everyday moment", "Any earlier reports or test results"];
            model = null;
        }
        return new Outcome(200, null, new JsonObject
        {
            ["questions"] = Array(questions), ["bring"] = Array(bring), ["source"] = model == null ? "built-in" : "ai"
        });
    }

    // The family keeps their (edited) questions with the appointment; the specialist sees them on the booking.
    public async Task<Outcome> SaveQuestionsAsync(ApplicationUser me, string? bookingId, string? text)
    {
        var b = await db.Bookings.FirstOrDefaultAsync(x => x.ClientId == bookingId);
        if (b == null) return new Outcome(404, "This appointment was not found. Reload the page.");
        if (!await families.CanAccessChildAsync(b.ChildId, me.Id)) return Outcome.Forbidden;
        if (!Open.Contains(b.Status)) return Outcome.Bad("Questions can be saved for upcoming appointments only.");
        text = (text ?? "").Trim();
        if (text.Length > MaxQuestions) return Outcome.Bad("Keep the questions under " + MaxQuestions + " characters.");
        var data = SpecialistDirectory.ParseObject(b.DataJson);
        if (text.Length == 0) { data.Remove("familyQuestions"); data.Remove("familyQuestionsAt"); }
        else { data["familyQuestions"] = text; data["familyQuestionsAt"] = DateTime.UtcNow.ToString("o"); }
        b.DataJson = data.ToJsonString();
        b.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return new Outcome(200, null, new JsonObject { ["familyQuestions"] = text });
    }

    // ================= 2. Report draft (specialist) =================

    public async Task<Outcome> ReportDraftAsync(Specialist me, string? bookingId, string? notes, CancellationToken ct)
    {
        var b = await bookings.Query().FirstOrDefaultAsync(x => x.ClientId == bookingId, ct);
        if (b == null) return new Outcome(404, "This appointment was not found. Reload the page.");
        if (b.SpecialistId != me.SpecialistId) return Outcome.Forbidden;
        if (b.Status is not (BookingService.Completed or BookingService.Confirmed)) return Outcome.Bad("Reports are written for confirmed or completed sessions.");
        if (await db.Reports.AnyAsync(r => r.BookingId == b.BookingId && r.Status == "submitted", ct))
            return Outcome.Bad("This report was already submitted.");
        notes = (notes ?? "").Trim();
        if (notes.Length < 15) return Outcome.Bad("Write a few quick notes first (at least a sentence).");
        if (notes.Length > MaxNotes) return Outcome.Bad("Keep the notes under " + MaxNotes + " characters.");
        if (!Use(me.UserId)) return Outcome.Busy;

        var arabicNotes = AiAssistantService.IsArabic(notes);
        var system = $"""
            You turn a child development specialist's quick session notes into a clear draft report for the child's family.
            Write everything in {(arabicNotes ? "Arabic" : "English")}, the language of the notes. Plain text, no Markdown.
            Use ONLY what the notes say. Never add findings, scores, diagnoses or medicines that are not in the notes.
            If the notes do not cover a part, keep that part short and general instead of inventing details.
            summary: 2 to 4 sentences about the session. observations: 2 to 5 short points.
            recommendations: 2 to 4 practical things the family can do at home. followUp: one or two sentences on the next step and when.
            {Knowledge(await assistant.KnowledgeAsync("specialist"))}
            """;
        var user = $"""
            Child: {AiAssistantService.FirstName(b.Child)}, {Age(b.Child, arabicNotes)}.
            Specialty: {b.Specialist.Specialty.NameEn}. Session type: {b.ConsultationType}.
            Specialist's notes:
            {notes}
            """;
        var schema = Schema(("summary", false, 0), ("observations", true, 5), ("recommendations", true, 4), ("followUp", false, 0));
        var (json, model) = await assistant.AskJsonAsync(system, user, schema, 900, ct);
        var summary = Clip(Text(json?["summary"]), 1800);
        if (json == null || summary.Length == 0) return Outcome.Offline;
        logger.LogInformation("Report draft for {Booking} prepared with {Model}.", b.ClientId, model);
        return new Outcome(200, null, new JsonObject
        {
            ["summary"] = summary,
            ["observations"] = Clip(string.Join("\n", List(json["observations"], 5, 400)), 2200),
            ["recommendations"] = Clip(string.Join("\n", List(json["recommendations"], 4, 400)), 2200),
            ["followUp"] = Clip(Text(json["followUp"]), 1000),
            ["model"] = model
        });
    }

    // ================= 3. Report explained (parent) =================

    public async Task<Outcome> ExplainReportAsync(ApplicationUser me, string? reportId, string? lang, CancellationToken ct)
    {
        var bookingId = reportId?.StartsWith("report_") == true ? reportId["report_".Length..] : null;
        var report = bookingId == null ? null : await reports.Query().FirstOrDefaultAsync(r => r.Booking.ClientId == bookingId, ct);
        if (report == null || report.Status != "submitted") return new Outcome(404, "This report was not found. Reload the page.");
        if (!await families.CanAccessChildAsync(report.Booking.ChildId, me.Id)) return Outcome.Forbidden;

        var key = lang == "ar" ? "ar" : "en";
        var data = SpecialistDirectory.ParseObject(report.DataJson);
        if (data["aiExplain"] is JsonObject saved && saved[key] is JsonObject done)
            return new Outcome(200, null, (JsonObject)done.DeepClone());   // explained before: no model needed
        if (!Use(me.Id)) return Outcome.Busy;

        var child = report.Booking.Child;
        var recommendations = report.ReportRecommendations.OrderBy(r => r.OrderNo).Select(r => "- " + r.Text);
        var system = $"""
            You explain a child development specialist's report to the child's family in plain, warm words.
            Write {(key == "ar" ? "in simple Arabic that a Jordanian family understands" : "in simple English")}. Plain text, no Markdown, no medical terms without explaining them.
            You are talking to the child's parents. {Address(child, key == "ar")}
            Explain ONLY what the report says. Do not add new findings, diagnoses, medicines, food advice or anything else that is not in the report,
            and never contradict the specialist. Start with what is going well, then what needs practice.
            meaning: 2 short paragraphs on what the report means for the child.
            atHome: 2 to 4 small steps for this week, taken from the specialist's recommendations.
            askSpecialist: 1 to 3 questions about words or points that ARE in the report and may be unclear to a parent.
            """;
        var user = $"""
            Child: {AiAssistantService.FirstName(child)}, {Age(child, key == "ar")}.
            Specialty: {report.Booking.Specialist.Specialty.NameEn}.
            Summary: {Clip(report.Summary, 1800)}
            Observations: {Clip(report.Observations, 2200)}
            Recommendations:
            {Clip(string.Join("\n", recommendations), 2200)}
            Follow-up: {Clip(report.FollowUpPlan, 1000)}
            Specialist's note to the family: {Clip(data["specialistNote"] is JsonValue n && n.TryGetValue<string>(out var note) ? note : "", 1000)}
            """;
        var schema = Schema(("meaning", false, 0), ("atHome", true, 4), ("askSpecialist", true, 3));
        var (json, model) = await assistant.AskJsonAsync(system, user, schema, 900, ct);
        var meaning = Clip(Text(json?["meaning"]), 2500);
        if (json == null || meaning.Length == 0) return Outcome.Offline;

        var result = new JsonObject
        {
            ["meaning"] = meaning,
            ["atHome"] = Array(List(json["atHome"], 4, 300)),
            ["askSpecialist"] = Array(List(json["askSpecialist"], 3, 300)),
            ["createdAt"] = DateTime.UtcNow.ToString("o"),
            ["model"] = model
        };
        var all = data["aiExplain"] as JsonObject ?? new JsonObject();
        all[key] = result.DeepClone();
        data["aiExplain"] = all;
        report.DataJson = data.ToJsonString();
        await db.SaveChangesAsync(ct);
        return new Outcome(200, null, result);
    }

    // ================= helpers =================

    // Counts uses per person per day (kept in memory; the limit only protects the local model from overuse).
    // The concern page counts its own uses (ConcernCoachService).
    internal bool Use(string userId, string tool = "ai-tools", int max = DailyUses)
    {
        var key = tool + ":" + userId + ":" + DateTime.UtcNow.ToString("yyyyMMdd");
        var used = cache.GetOrCreate(key, e => { e.AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1); return 0; });
        if (used >= max) return false;
        cache.Set(key, used + 1, TimeSpan.FromDays(1));
        return true;
    }

    // How to refer to the child, so a small model does not write "your brother" or the wrong gender.
    private static string Address(Child child, bool arabic)
    {
        var name = AiAssistantService.FirstName(child);
        var girl = string.Equals(child.Gender, "female", StringComparison.OrdinalIgnoreCase);
        return arabic
            ? $"The child is the parents' own {(girl ? "daughter" : "son")}: write \"{(girl ? "بنتكم" : "ابنكم")} {name}\" or just \"{name}\", and use {(girl ? "feminine" : "masculine")} Arabic for the child."
            : $"The child is the parents' own {(girl ? "daughter" : "son")}: write \"{name}\" or \"your child\", with {(girl ? "she/her" : "he/him")}.";
    }

    // The age written out, so the model copies it instead of doing arithmetic.
    internal static string Age(Child child, bool arabic)
    {
        var m = AiAssistantService.AgeMonths(child);
        var (y, r) = (m / 12, m % 12);
        var ar = y == 0 ? m + " شهر" : (y == 1 ? "سنة" : y == 2 ? "سنتين" : y + " سنين") + (r > 0 ? " و" + r + " شهر" : "");
        return arabic ? $"{m} months old (if you mention the age, write exactly: {ar})" : $"{m} months old ({y} years {r} months)";
    }

    internal static string Knowledge(string facts) =>
        facts.Length == 0 ? "" : "Guidance written by the RAFIQ team (follow it):\n" + facts;

    // A JSON schema for Ollama: each field is a string, or a list of strings (with a maximum count).
    private static JsonObject Schema(params (string Name, bool IsList, int Max)[] fields)
    {
        var props = new JsonObject();
        foreach (var (name, isList, max) in fields)
            props[name] = isList
                ? new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" }, ["maxItems"] = max }
                : new JsonObject { ["type"] = "string" };
        return new JsonObject
        {
            ["type"] = "object", ["properties"] = props,
            ["required"] = new JsonArray(fields.Select(f => (JsonNode)f.Name).ToArray())
        };
    }

    internal static string Text(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) ? s.Replace("**", "").Trim() : "";

    internal static List<string> List(JsonNode? node, int max, int maxLength) =>
        node is JsonArray a
            ? a.Select(Text).Where(s => s.Length > 0).Select(s => Clip(s.TrimStart('-', '•', '*', ' '), maxLength)).Take(max).ToList()
            : [];

    internal static JsonArray Array(IEnumerable<string> items) => new(items.Select(i => (JsonNode)i).ToArray());

    internal static string Clip(string? text, int max)
    {
        text = (text ?? "").Trim();
        return text.Length > max ? text[..max] : text;
    }
}
