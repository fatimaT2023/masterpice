using System.Text.Json;
using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// Reads everything a signed-in parent may see from the database and shapes it the way the page scripts expect
// (same field names as before). Views/Shared/_SessionBridge.cshtml puts the result in the page; nothing is read
// from browser storage any more.
public class ParentPageData(ApplicationDbContext db, FamilyService families, SpecialistPageData specialists, BookingService bookings,
    ChildRecordService records, ReportService reports, MessagingService messaging, NotificationService notices, AiAssistantService assistant,
    SupportService support, ContentLibraryService library)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Family keys.
    public static readonly string[] FamilyKeys =
    [
        "rafiqChildren", "rafiqFamilies", "rafiqCaregiverInvitationsPreview",
        "rafiqFamilyMemberships", "rafiqParentMemberships", "rafiqSubscriptions", "rafiqFamilyBillingTransfers"
    ];

    // Keys the page scripts use, served from the database for parents (see wwwroot/shared/rafiq-data.js).
    public static readonly string[] Keys =
        ["rafiqUsers", .. FamilyKeys, .. SpecialistPageData.DirectoryKeys, "rafiqBookings", "rafiqMeetingRooms", "rafiqPayments", "rafiqSpecialistReports",
         "rafiqDirectConversations", "rafiqCareConnections", "rafiqCareReviews", "rafiqNotifications", "rafiqAIUsage", "rafiqSupportTickets", "rafiqPausedActivities", "rafiqPlayIdeas", "rafiqVaccines"];
    public static readonly string[] Prefixes =
    [
        "rafiqParentProfile_", "rafiqConcernJourney_", "rafiqScreeningJourney_", "rafiqConcernArea_", .. SpecialistPageData.DirectoryPrefixes,
        .. ChildRecordService.Prefixes, "rafiqActivityProfile_", "rafiqPlayPreferences_", "rafiqDailyAssignments_",
        "rafiqNotificationPreferences_", AiAssistantService.ChatPrefix
    ];

    // Small per-child documents kept in Children.ProfileJson ("_extra"): page key prefix → name.
    public static readonly Dictionary<string, string> ExtraPrefixes = new()
    {
        ["rafiqActivityProfile_"] = "activityProfile",
        ["rafiqPlayPreferences_"] = "playPreferences",
        ["rafiqDailyAssignments_"] = "dailyAssignments"
    };

    public async Task<Dictionary<string, string?>> BuildAsync(ApplicationUser me)
    {
        var data = new Dictionary<string, string?>();

        var children = await families.AccessibleChildren(me.Id)
            .Include(c => c.Family)
            .AsNoTracking()
            .ToListAsync();

        // Families: my own, those I am a member of, and those of children shared with me.
        var familyIds = children.Select(c => c.FamilyId)
            .Concat(await db.FamilyMembers.Where(m => m.UserId == me.Id).Select(m => m.FamilyId).ToListAsync())
            .Concat(await db.Families.Where(f => f.UserId == me.Id).Select(f => f.FamilyId).ToListAsync())
            .Distinct().ToList();
        var familyRows = await db.Families.Where(f => familyIds.Contains(f.FamilyId)).AsNoTracking().ToListAsync();
        var ownedFamilyIds = familyRows.Where(f => f.UserId == me.Id).Select(f => f.FamilyId).ToList();

        // Invitations: all of my families, plus the ones sent to my e-mail.
        var email = (me.Email ?? "").ToLowerInvariant();
        var invitations = await db.FamilyInvitations
            .Include(i => i.Child).Include(i => i.Family)
            .Where(i => ownedFamilyIds.Contains(i.FamilyId) || i.Email == email || i.AcceptedUserId == me.Id)
            .AsNoTracking().ToListAsync();

        // People: me, owners and members of my families, and caregivers who accepted my invitations.
        var peopleIds = familyRows.Select(f => f.UserId)
            .Concat(await db.FamilyMembers.Where(m => familyIds.Contains(m.FamilyId)).Select(m => m.UserId).ToListAsync())
            .Concat(invitations.Where(i => i.AcceptedUserId != null).Select(i => i.AcceptedUserId!))
            .Append(me.Id).Distinct().ToList();
        var people = await db.Users.Where(u => peopleIds.Contains(u.Id)).AsNoTracking().ToListAsync();

        data["rafiqUsers"] = Serialize(people.Select(u => UserToClient(u, "parent")));

        await FillFamiliesAsync(data, children, familyRows, invitations);

        // Caregiver profiles (Settings page) of the people above.
        foreach (var person in people)
            data["rafiqParentProfile_" + person.Id] = string.IsNullOrEmpty(person.ProfileJson) ? null : person.ProfileJson;

        // Concern check and screening progress of each child.
        var childIds = children.Select(c => c.ChildId).ToList();
        var concerns = await db.ConcernChecks.Where(c => childIds.Contains(c.ChildId))
            .OrderByDescending(c => c.UpdatedAt).AsNoTracking().ToListAsync();
        foreach (var child in children)
        {
            data["rafiqConcernJourney_" + child.ClientId] = concerns.FirstOrDefault(c => c.ChildId == child.ChildId)?.AnswersJson;
            var extra = Extra(child);
            data["rafiqScreeningJourney_" + child.ClientId] = extra?["screeningJourney"]?.GetValue<string>();
            data["rafiqConcernArea_" + child.ClientId] = extra?["concernArea"]?.GetValue<string>();
            foreach (var (prefix, name) in ExtraPrefixes)
                data[prefix + child.ClientId] = extra?[name]?.GetValue<string>();
        }

        // Health, growth, vaccinations, observations, milestone ticks, report follow-ups and album of each child.
        await records.FillAsync(data, children);

        // Approved specialists (the parent's directory).
        await specialists.FillDirectoryAsync(data, viewer: null);

        // Appointments of the children I may open, and the payments I made or my families' plan payments.
        var accessible = families.AccessibleChildren(me.Id).Select(c => c.ChildId);
        await bookings.FillAsync(data, bookings.Query().Where(b => accessible.Contains(b.ChildId)), withNotes: false);
        await bookings.FillPaymentsAsync(data, db.Payments.Where(p =>
            p.UserId == me.Id || (p.SubscriptionId != null && familyIds.Contains(p.Subscription!.FamilyId))));
        // Submitted specialist reports about these children.
        await reports.FillAsync(data, reports.Query().Where(r => r.Status == "submitted" && accessible.Contains(r.Booking.ChildId)), full: true);
        // Conversations with specialists, notifications and the assistant chats (each parent's chat is private).
        await messaging.FillAsync(data, messaging.ForParent(me.Id));
        await notices.FillAsync(data, me);
        await assistant.FillAsync(data, me, children);
        data["rafiqPausedActivities"] = await library.PausedPlayJsonAsync();   // play ideas the administrator turned off, added or changed
        data["rafiqPlayIdeas"] = await library.PlayJsonAsync();
        data["rafiqVaccines"] = await library.VaccinesJsonAsync();
        await support.FillAsync(data, me.Id);   // own help-center requests (read-only here; saved by SupportController)
        return data;
    }

    // Children, families, invitations, plans and billing requests in the page shapes. Used for parents and admins.
    public async Task FillFamiliesAsync(Dictionary<string, string?> data, List<Child> children, List<Family> familyRows,
        List<FamilyInvitation> invitations)
    {
        var familyIds = familyRows.Select(f => f.FamilyId).ToList();

        data["rafiqChildren"] = new JsonArray(children.Select(c => (JsonNode)ChildToClient(c)).ToArray()).ToJsonString();

        data["rafiqFamilies"] = Serialize(familyRows.Select(f => new
        {
            id = FamilyService.FamilyClientId(f),
            ownerId = f.UserId,
            billingOwnerId = FamilyService.BillingUserId(f),
            billingPaused = f.BillingPaused,
            billingResetReason = f.BillingNote,
            name = f.Name
        }));

        data["rafiqCaregiverInvitationsPreview"] = Serialize(invitations.Select(InvitationToClient));

        // Subscriptions and the current plan of each family.
        var subscriptions = await db.Subscriptions.Include(s => s.Plan).Include(s => s.Payments)
            .Where(s => familyIds.Contains(s.FamilyId)).AsNoTracking().ToListAsync();
        var payerIds = subscriptions.SelectMany(s => s.Payments).Select(p => p.UserId).Distinct().ToList();
        var payers = await db.Users.Where(u => payerIds.Contains(u.Id)).AsNoTracking().ToDictionaryAsync(u => u.Id);
        var familyById = familyRows.ToDictionary(f => f.FamilyId);
        data["rafiqSubscriptions"] = Serialize(subscriptions.Select(s => SubscriptionToClient(s, familyById[s.FamilyId], payers)));
        var latest = new JsonObject();
        foreach (var group in subscriptions.GroupBy(s => s.FamilyId))
        {
            var current = group.OrderByDescending(s => s.StartDate).ThenByDescending(s => s.SubscriptionId).First();
            latest[FamilyService.FamilyClientId(familyById[group.Key])] =
                JsonSerializer.SerializeToNode(SubscriptionToClient(current, familyById[group.Key], payers), Json);
        }
        data["rafiqFamilyMemberships"] = latest.ToJsonString();
        data["rafiqParentMemberships"] = "{}";

        var transfers = await db.BillingTransfers.Include(t => t.Family)
            .Where(t => familyIds.Contains(t.FamilyId)).AsNoTracking().ToListAsync();
        data["rafiqFamilyBillingTransfers"] = Serialize(transfers.Select(t => new
        {
            id = t.ClientId,
            familyId = FamilyService.FamilyClientId(t.Family),
            from = t.FromUserId,
            to = t.ToUserId,
            status = t.Status,
            adminRequested = t.AdminRequested,
            createdAt = t.CreatedAt
        }));
    }

    // ---- shapes used by the page scripts ----

    public static object UserToClient(ApplicationUser u, string role) => new
    {
        id = u.Id,
        fullName = u.FullName,
        email = u.Email,
        phone = u.PhoneNumber,
        role,
        accountStatus = u.Status,
        createdAt = u.CreatedAt
    };

    public static JsonObject ChildToClient(Child c)
    {
        JsonObject result;
        try { result = JsonNode.Parse(c.ProfileJson ?? "{}") as JsonObject ?? new JsonObject(); }
        catch (JsonException) { result = new JsonObject(); }
        result.Remove("_extra");

        // Columns are the source of truth for the core fields and for ownership.
        result["id"] = c.ClientId;
        result["name"] = c.Name;
        result["dateOfBirth"] = c.DateOfBirth.ToString("yyyy-MM-dd");
        result["gender"] = c.Gender;
        result["bornBeforeDueDate"] = c.BornEarly ? "yes" : (result["bornBeforeDueDate"]?.GetValue<string>() == "unsure" ? "unsure" : "no");
        result["expectedDueDate"] = c.ExpectedDueDate?.ToString("yyyy-MM-dd") ?? "";
        result["familyId"] = FamilyService.FamilyClientId(c.Family);
        result["parentId"] = c.Family.UserId;
        result["primaryManagerId"] = FamilyService.PrimaryManagerId(c);
        if (c.ResponsibilityHold) result["responsibilityHold"] = true; else result.Remove("responsibilityHold");
        result["createdAt"] = c.CreatedAt.ToString("o");
        result["updatedAt"] = c.UpdatedAt.ToString("o");
        if (c.ArchivedAt.HasValue) result["archivedAt"] = c.ArchivedAt.Value.ToString("o"); else result.Remove("archivedAt");
        return result;
    }

    public static JsonObject? Extra(Child c)
    {
        try { return (JsonNode.Parse(c.ProfileJson ?? "{}") as JsonObject)?["_extra"] as JsonObject; }
        catch (JsonException) { return null; }
    }

    public static object InvitationToClient(FamilyInvitation i) => new
    {
        id = i.Token,
        groupId = i.GroupId,
        childId = i.Child.ClientId,
        childName = i.Child.Name,
        ownerId = i.Family.UserId,
        invitedBy = i.InvitedByUserId,
        email = i.Email,
        relationship = i.Relationship,
        permission = i.Permission,
        status = i.Status,
        acceptedUserId = i.AcceptedUserId,
        createdAt = i.CreatedAt,
        expiresAt = i.ExpiresAt
    };

    public static object SubscriptionToClient(Subscription s, Family f, Dictionary<string, ApplicationUser> payers)
    {
        var payment = s.Payments.OrderByDescending(p => p.PaidAt).FirstOrDefault();
        payers.TryGetValue(payment?.UserId ?? "", out var payer);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var active = s.Status == "active" && (s.EndDate == null || s.EndDate >= today);
        return new
        {
            id = "sub_" + s.SubscriptionId,
            familyId = FamilyService.FamilyClientId(f),
            parentId = payment?.UserId ?? f.UserId,
            payerId = payment?.UserId ?? f.UserId,
            parentName = payer?.FullName ?? "",
            parentEmail = payer?.Email ?? "",
            plan = s.Plan.Name.ToLowerInvariant(),
            status = active ? "active" : "expired",
            cancelAtPeriodEnd = s.CancelAtPeriodEnd,
            amount = payment?.Amount,
            currency = payment?.Currency,
            activatedAt = s.StartDate.ToDateTime(TimeOnly.MinValue).ToString("o"),
            expiresAt = (s.EndDate ?? today).ToDateTime(new TimeOnly(23, 59)).ToString("o")
        };
    }

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Json);
}
