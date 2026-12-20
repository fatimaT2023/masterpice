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

    // Directory prefixes plus what families share with a following specialist (observations, activity profile).
    public static readonly string[] Prefixes = [.. DirectoryPrefixes, "rafiqAgeObservations_", "rafiqActivityProfile_"];

    public async Task<Dictionary<string, string?>> BuildAsync(ApplicationUser me)
    {
        var data = new Dictionary<string, string?>
        {
            ["rafiqUsers"] = ParentPageData.Serialize(new[] { ParentPageData.UserToClient(me, "specialist") }),
        };
        var own = await directory.Query().AsNoTracking().FirstOrDefaultAsync(s => s.UserId == me.Id);
        await FillDirectoryAsync(data, own);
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

// What the admin pages read: every account, every specialist (with review details and documents),
// families and plans (no clinical records), the audit log and platform settings.
public class AdminPageData(ApplicationDbContext db, SpecialistDirectory directory, ParentPageData parents, BookingService bookings, ReportService reports,
    SupportService support, AdminContentService content,
    Microsoft.AspNetCore.Identity.UserManager<ApplicationUser> userManager)
{
    public static readonly string[] Keys =
    [
        "rafiqUsers", .. ParentPageData.FamilyKeys, .. SpecialistPageData.DirectoryKeys,
        "rafiqAccountActionAudit", "rafiqAdminSettings", "rafiqBookings", "rafiqMeetingRooms", "rafiqPayments", "rafiqSpecialistReports",
        "rafiqSupportTickets", AdminContentService.KnowledgeKey, AdminContentService.SafetyKey, .. AdminContentService.ContentKeys
    ];

    public async Task<Dictionary<string, string?>> BuildAsync()
    {
        var data = new Dictionary<string, string?>();

        var specialistIds = (await userManager.GetUsersInRoleAsync(AppRoles.Specialist)).Select(u => u.Id).ToHashSet();
        var adminIds = (await userManager.GetUsersInRoleAsync(AppRoles.Admin)).Select(u => u.Id).ToHashSet();
        var users = await db.Users.AsNoTracking().Where(u => !adminIds.Contains(u.Id)).OrderBy(u => u.CreatedAt).ToListAsync();
        data["rafiqUsers"] = ParentPageData.Serialize(users.Select(u =>
            ParentPageData.UserToClient(u, specialistIds.Contains(u.Id) ? "specialist" : "parent")));

        // Families (no concern checks or profiles: admins never see clinical records here).
        var children = await db.Children.Include(c => c.Family).AsNoTracking().ToListAsync();
        var familyRows = await db.Families.AsNoTracking().ToListAsync();
        var invitations = await db.FamilyInvitations.Include(i => i.Child).Include(i => i.Family).AsNoTracking().ToListAsync();
        await parents.FillFamiliesAsync(data, children, familyRows, invitations);

        var specialists = await directory.Query().AsNoTracking().OrderBy(s => s.CreatedAt).ToListAsync();
        var ratings = await bookings.RatingsAsync();
        data["rafiqSpecialists"] = new JsonArray(specialists.Select(s =>
            (JsonNode)SpecialistPageData.WithRating(SpecialistDirectory.ToClient(s, full: true), s, ratings)).ToArray()).ToJsonString();
        await bookings.FillAvailabilityAsync(data, specialists);
        // Appointments and payments (no session notes: those stay between the family and the specialist).
        await bookings.FillAsync(data, bookings.Query(), withNotes: false);
        await bookings.FillPaymentsAsync(data, db.Payments);
        // Reports: status and dates only (the content stays between the family and the specialist).
        await reports.FillAsync(data, reports.Query(), full: false);
        data["rafiqSpecialistProfile"] = null;
        data["rafiqCommissionRate"] = (await directory.CommissionRateAsync()).ToString(CultureInfo.InvariantCulture);
        data["rafiqAdminSettings"] = await directory.SettingAsync("adminSettings");
        // Help-center requests (the overview counts open ones), the assistant's knowledge and safety rules, content lists.
        await support.FillAsync(data, null);
        await content.FillAsync(data);

        // Audit log and the latest activation decision of each account.
        var emails = users.ToDictionary(u => u.Id, u => u.Email);
        var actions = await db.AdminActions.Include(a => a.User).AsNoTracking().OrderBy(a => a.CreatedAt).ToListAsync();
        var audit = new JsonArray();
        foreach (var a in actions)
        {
            var entry = SpecialistDirectory.ParseObject(a.DetailsJson);
            entry["id"] = "act_" + a.ActionId;
            entry["action"] = a.ActionType;
            entry["reason"] = a.Reason;
            if (a.TargetUserId != null)
            {
                entry["accountId"] = a.TargetUserId;
                entry["email"] ??= emails.GetValueOrDefault(a.TargetUserId);
                entry["role"] ??= specialistIds.Contains(a.TargetUserId) ? "specialist" : "parent";
            }
            if (a.ActionType is "account-deactivated" or "account-reactivated")
                entry["status"] = a.ActionType == "account-deactivated" ? "inactive" : "active";
            entry["updatedAt"] = a.CreatedAt.ToString("o");
            entry["updatedBy"] = a.User.Email;
            audit.Add(entry);
        }
        data["rafiqAccountActionAudit"] = audit.ToJsonString();

        var restrictions = new JsonArray();
        foreach (var latest in audit.OfType<JsonObject>()
                     .Where(e => e["action"]?.GetValue<string>() is "account-deactivated" or "account-reactivated")
                     .GroupBy(e => e["accountId"]?.GetValue<string>())
                     .Select(g => g.Last()))
        {
            var id = latest["accountId"]?.GetValue<string>();
            var user = users.FirstOrDefault(u => u.Id == id);
            if (user == null) continue;
            restrictions.Add(new JsonObject
            {
                ["accountId"] = id,
                ["email"] = user.Email,
                ["role"] = latest["role"]?.DeepClone(),
                ["status"] = user.Status,
                ["reason"] = latest["reason"]?.DeepClone(),
                ["updatedAt"] = latest["updatedAt"]?.DeepClone(),
                ["updatedBy"] = latest["updatedBy"]?.DeepClone()
            });
        }
        data["rafiqAccountRestrictions"] = restrictions.ToJsonString();
        return data;
    }
}
