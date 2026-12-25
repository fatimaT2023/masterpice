using System.Globalization;
using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// What a signed-in specialist's pages read from the database, and the specialist directory used by every role.
public class SpecialistPageData(ApplicationDbContext db, SpecialistDirectory directory, BookingService bookings, ReportService reports,
    MessagingService messaging, SupportService support)
{
    // Served to parents, specialists and admins.
    public static readonly string[] DirectoryKeys =
        ["rafiqSpecialists", "rafiqSpecialistProfile", "rafiqAccountRestrictions", "rafiqCommissionRate"];

    // Working hours and taken times of each listed specialist: rafiqAvailability_<specialist id>.
    public static readonly string[] DirectoryPrefixes = ["rafiqAvailability_"];

    public static readonly string[] Keys = ["rafiqUsers", .. DirectoryKeys, "rafiqBookings", "rafiqMeetingRooms", "rafiqConsultations",
        "rafiqSpecialistReports", "rafiqChildren", "rafiqDirectConversations", "rafiqCareConnections", "rafiqCareReviews", "rafiqSupportTickets"];

    // Which subjects the bell shows (chosen on the settings page).
    private const string SettingsPrefix = "rafiqSpecialistSettings_";

    // Directory prefixes plus what families share with a following specialist (observations, activity profile).
    public static readonly string[] Prefixes = [.. DirectoryPrefixes, "rafiqAgeObservations_", "rafiqActivityProfile_", SettingsPrefix];

    public async Task<Dictionary<string, string?>> BuildAsync(ApplicationUser me)
    {
        var data = new Dictionary<string, string?>
        {
            ["rafiqUsers"] = ParentPageData.Serialize(new[] { ParentPageData.UserToClient(me, "specialist") }),
        };
        var own = await directory.Query().AsNoTracking().FirstOrDefaultAsync(s => s.UserId == me.Id);
        await FillDirectoryAsync(data, own);
        if (own != null) data[SettingsPrefix + own.ClientId] = ParentPageData.Serialize(new { notifications = SpecialistPracticeService.NoticesOf(own) });
        await support.FillAsync(data, me.Id);   // own help-center requests
        // My appointments only (with my session notes).
        var ownId = own?.SpecialistId ?? -1;
        await bookings.FillAsync(data, bookings.Query().Where(b => b.SpecialistId == ownId), withNotes: true);
        await reports.FillAsync(data, reports.Query().Where(r => r.Booking.SpecialistId == ownId), full: true);
        // The children I have appointments or conversations with: name, birth date and primary parent only
        // (the report form needs the age; messages check the child belongs to the thread's family).
        var kids = await db.Children.Include(c => c.Family).AsNoTracking()
            .Where(c => db.Bookings.Any(b => b.SpecialistId == ownId && b.ChildId == c.ChildId) ||
                        db.Conversations.Any(t => t.SpecialistId == ownId && t.ChildId == c.ChildId))
            .ToListAsync();
        data["rafiqChildren"] = new JsonArray(kids.Select(c => (JsonNode)new JsonObject
        {
            ["id"] = c.ClientId, ["name"] = c.Name, ["parentId"] = c.Family.UserId,
            ["dateOfBirth"] = c.DateOfBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        }).ToArray()).ToJsonString();
        // Conversations with families, their follow-up requests, and what each family chose to share.
        await messaging.FillAsync(data, messaging.ForSpecialist(ownId));
        if (own != null) await messaging.FillSharedRecordsAsync(data, own);
        return data;
    }

    // Approved specialists with active accounts (public profile), plus the viewer's own full record.
    public async Task FillDirectoryAsync(Dictionary<string, string?> data, Specialist? viewer)
    {
        var approved = await directory.Query().AsNoTracking()
            .Where(s => s.VerificationStatus == "approved" && s.User.Status == "active")
            .ToListAsync();
        var ratings = await bookings.RatingsAsync();
        var list = approved.Where(s => s.SpecialistId != viewer?.SpecialistId)
            .Select(s => (JsonNode)WithRating(SpecialistDirectory.ToClient(s, full: false), s, ratings)).ToList();
        if (viewer != null) list.Add(WithRating(SpecialistDirectory.ToClient(viewer, full: true), viewer, ratings));

        data["rafiqSpecialists"] = new JsonArray(list.ToArray()).ToJsonString();
        data["rafiqSpecialistProfile"] = viewer == null ? null : WithRating(SpecialistDirectory.ToClient(viewer, full: true), viewer, ratings).ToJsonString();
        await bookings.FillAvailabilityAsync(data, viewer == null || approved.Any(s => s.SpecialistId == viewer.SpecialistId) ? approved : [.. approved, viewer]);
        data["rafiqAccountRestrictions"] = "[]";   // inactive accounts are simply not listed
        data["rafiqCommissionRate"] = (await directory.CommissionRateAsync()).ToString(CultureInfo.InvariantCulture);
    }

    // Rating = average of the families' reviews after completed sessions.
    public static JsonObject WithRating(JsonObject record, Specialist s, Dictionary<int, (double Rating, int Count)> ratings)
    {
        if (ratings.TryGetValue(s.SpecialistId, out var r)) { record["rating"] = r.Rating; record["reviews"] = r.Count; }
        return record;
    }
}
