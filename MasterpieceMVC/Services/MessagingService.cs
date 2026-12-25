using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// Family ↔ specialist messaging and ongoing follow-up ("care connections").
// Rules (the page scripts show the same ones, the server is the one that enforces them):
//  - a parent who can open the child starts the thread with an approved, active specialist;
//  - the parent asks for follow-up; only that specialist accepts or declines; the parent can stop it;
//  - messages flow only while the follow-up is active (one introduction is allowed with a pending request);
//  - the specialist sees only the observations/activities the family chose to share, from the date they chose.
public class MessagingService(ApplicationDbContext db, FamilyService families, NotificationService notices)
{
    public record Result(int Status, string? Message)
    {
        public static readonly Result Ok = new(200, null);
        public static Result Bad(string m) => new(400, m);
        public static readonly Result Denied = new(403, "Not allowed.");
    }

    public const int MaxMessageLength = 2000;
    public const int MaxMessagesPerThread = 500;
    private static readonly string[] Scopes = ["observations", "activities"];
    private static readonly string[] ReviewDecisions = ["reviewed", "clarification", "adapt_activity", "appointment"];

    private static string? Str(JsonObject? o, string key) =>
        o?[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    private static bool Flag(JsonObject? o, string key) =>
        o?[key] is JsonValue v && v.TryGetValue<bool>(out var b) && b;
    private static string Stamp(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToString("o");

    private IQueryable<Conversation> Threads() => db.Conversations
        .Include(t => t.Child).ThenInclude(c => c.Family).ThenInclude(f => f.User)
        .Include(t => t.Specialist).ThenInclude(s => s.User)
        .Include(t => t.Messages).ThenInclude(m => m.User);

    public static bool SpecialistAvailable(Specialist s) =>
        s.VerificationStatus == "approved" && s.User.Status == "active";

    // ---------- reading ----------

    public static JsonObject ThreadToClient(Conversation t)
    {
        var data = SpecialistDirectory.ParseObject(t.DataJson);
        var messages = new JsonArray();
        foreach (var m in t.Messages.OrderBy(m => m.SentAt).ThenBy(m => m.MessageId))
        {
            var fromSpecialist = m.UserId == t.Specialist.UserId;
            var row = new JsonObject
            {
                ["id"] = m.ClientId ?? "m" + m.MessageId,
                ["senderRole"] = fromSpecialist ? "specialist" : "parent",
                ["senderId"] = fromSpecialist ? t.Specialist.ClientId : m.UserId,
                ["senderName"] = m.User.FullName,
                ["text"] = m.Body,
                ["createdAt"] = Stamp(m.SentAt)
            };
            if (m.IntroRequestId != null) { row["introRequestId"] = m.IntroRequestId; row["introRequestAt"] = m.IntroRequestId; }
            messages.Add(row);
        }
        return new JsonObject
        {
            ["id"] = t.ClientId,
            ["parentId"] = t.Child.Family.UserId,
            ["parentName"] = t.Child.Family.User.FullName,
            ["specialistId"] = t.Specialist.ClientId,
            ["specialistName"] = t.Specialist.User.FullName,
            ["childId"] = t.Child.ClientId,
            ["childName"] = t.Child.Name,
            ["messages"] = messages,
            ["readAt"] = data["readAt"]?.DeepClone() ?? new JsonObject(),
            ["readCounts"] = data["readCounts"]?.DeepClone() ?? new JsonObject(),
            ["updatedAt"] = Stamp(t.UpdatedAt)
        };
    }

    public static JsonObject ConnectionToClient(CareConnection c, Conversation t)
    {
        var o = SpecialistDirectory.ParseObject(c.DataJson);
        o["status"] = c.Status;
        o["scopes"] = new JsonArray(ScopesOf(c).Select(s => (JsonNode)s).ToArray());
        o["requestedAt"] = Stamp(c.RequestedAt);
        o["respondedAt"] = c.RespondedAt == null ? null : Stamp(c.RespondedAt.Value);
        o["threadId"] = t.ClientId;
        o["parentId"] = t.Child.Family.UserId;
        o["childId"] = t.Child.ClientId;
        o["specialistId"] = t.Specialist.ClientId;
        o["updatedAt"] = Stamp(c.UpdatedAt);
        return o;
    }

    private static string[] ScopesOf(CareConnection c) =>
        Scopes.Where(s => s == "observations" ? c.ShareObservations : c.ShareActivities).ToArray();

    // Threads, connections and reviews for the given conversations.
    public async Task FillAsync(Dictionary<string, string?> data, IQueryable<Conversation> visible)
    {
        var threads = await visible.AsNoTracking()
            .Include(t => t.Child).ThenInclude(c => c.Family).ThenInclude(f => f.User)
            .Include(t => t.Specialist).ThenInclude(s => s.User)
            .Include(t => t.Messages).ThenInclude(m => m.User)
            .AsSplitQuery().ToListAsync();
        var pairs = threads.Select(t => new { t.ChildId, t.SpecialistId }).ToList();
        var childIds = threads.Select(t => t.ChildId).Distinct().ToList();
        var connections = await db.CareConnections.AsNoTracking().Where(c => childIds.Contains(c.ChildId)).ToListAsync();

        var connectionList = new JsonArray();
        var reviews = new JsonArray();
        foreach (var t in threads)
        {
            var c = connections.FirstOrDefault(x => x.ChildId == t.ChildId && x.SpecialistId == t.SpecialistId);
            if (c != null) connectionList.Add(ConnectionToClient(c, t));
            if (SpecialistDirectory.ParseObject(t.DataJson)["reviews"] is JsonArray list)
                foreach (var r in list) reviews.Add(r!.DeepClone());
        }
        data["rafiqDirectConversations"] = new JsonArray(threads.Select(t => (JsonNode)ThreadToClient(t)).ToArray()).ToJsonString();
        data["rafiqCareConnections"] = connectionList.ToJsonString();
        data["rafiqCareReviews"] = reviews.ToJsonString();
    }

    // The same data for a page that is already open, with a fingerprint so an unchanged answer need not be sent again.
    public async Task<(Dictionary<string, string?> Values, string Version)> CurrentAsync(IQueryable<Conversation> visible)
    {
        var values = new Dictionary<string, string?>();
        await FillAsync(values, visible.OrderBy(t => t.ConversationId));
        var text = string.Join('\n', values.OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => v.Value));
        return (values, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
    }

    // Threads a parent may open: those of the children they can open.
    public IQueryable<Conversation> ForParent(string userId) =>
        db.Conversations.Where(t => families.AccessibleChildren(userId).Any(c => c.ChildId == t.ChildId));

    public IQueryable<Conversation> ForSpecialist(int specialistId) =>
        db.Conversations.Where(t => t.SpecialistId == specialistId);

    // What the following specialist may read about a child: only the shared kinds, and only from the date the
    // family chose (unless they included earlier records). Nothing at all unless the follow-up is active.
    public async Task FillSharedRecordsAsync(Dictionary<string, string?> data, Specialist me)
    {
        if (!SpecialistAvailable(me)) return;
        var active = await db.CareConnections.AsNoTracking().Include(c => c.Child)
            .Where(c => c.SpecialistId == me.SpecialistId && c.Status == "active").ToListAsync();
        foreach (var c in active)
        {
            var extra = SpecialistDirectory.ParseObject(c.DataJson);
            var includeEarlier = !(extra["includeEarlierRecords"] is JsonValue v && v.TryGetValue<bool>(out var b) && !b);
            var since = extra["scopeSince"] as JsonObject;
            var rows = await db.Observations.AsNoTracking().Where(o => o.ChildId == c.ChildId && o.DeletedAt == null).OrderBy(o => o.CreatedAt).ToListAsync();
            var list = new JsonArray();
            foreach (var o in rows)
            {
                var scope = o.ObservationType == "daily-moment" ? "activities" : o.ObservationType is "observation" or "concern" ? "observations" : null;
                if (scope == null || !ScopesOf(c).Contains(scope)) continue;
                if (!includeEarlier)
                {
                    var from = Str(since, scope) ?? Stamp(c.RequestedAt);
                    if (string.CompareOrdinal(Stamp(o.CreatedAt), from) < 0) continue;
                }
                var stored = SpecialistDirectory.ParseObject(o.DataJson);
                var r = new JsonObject
                {
                    ["id"] = o.ClientId, ["childId"] = c.Child.ClientId, ["type"] = o.ObservationType, ["text"] = o.Text,
                    ["createdAt"] = Stamp(o.CreatedAt), ["updatedAt"] = Stamp(o.UpdatedAt)
                };
                foreach (var key in new[] { "note", "createdBy", "createdByName", "updatedByName", "activityId", "targetSkill", "difficulty", "activityTitle", "outcome" })
                    if (stored[key] != null) r[key] = stored[key]!.DeepClone();
                list.Add(r);
            }
            data["rafiqAgeObservations_" + c.Child.ClientId] = list.ToJsonString();
            if (Flag(extra, "allowActivityGuidance") && c.ShareActivities)
                data["rafiqActivityProfile_" + c.Child.ClientId] = SpecialistDirectory.ParseObject(c.Child.ProfileJson)["_extra"]?["activityProfile"]?.ToJsonString();
        }
    }

    // ---------- parent and specialist actions ----------

    // A parent opens a thread with a specialist about a child (or gets the one that exists).
    public async Task<Result> StartAsync(ApplicationUser me, JsonObject input)
    {
        var id = Str(input, "id");
        if (string.IsNullOrWhiteSpace(id) || id.Length > 64) return Result.Bad("The conversation could not be read.");
        var child = await db.Children.FirstOrDefaultAsync(c => c.ClientId == Str(input, "childId"));
        if (child == null || !await families.CanAccessChildAsync(child.ChildId, me.Id)) return Result.Denied;
        var specialist = await db.Specialists.Include(s => s.User).FirstOrDefaultAsync(s => s.ClientId == Str(input, "specialistId"));
        if (specialist == null || !SpecialistAvailable(specialist)) return Result.Bad("This specialist is not currently available for messages.");
        if (await db.Conversations.AnyAsync(t => t.ChildId == child.ChildId && t.SpecialistId == specialist.SpecialistId)) return Result.Ok;
        if (await db.Conversations.AnyAsync(t => t.ClientId == id)) return Result.Bad("The conversation could not be read.");
        db.Conversations.Add(new Conversation { ClientId = id, ChildId = child.ChildId, SpecialistId = specialist.SpecialistId, UserId = me.Id });
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    private async Task<(Conversation? Thread, Result Refused)> OpenAsync(string? threadId, ApplicationUser me, Specialist? asSpecialist)
    {
        var t = await Threads().AsSplitQuery().FirstOrDefaultAsync(x => x.ClientId == threadId);
        if (t == null) return (null, Result.Denied);
        var allowed = asSpecialist != null
            ? t.SpecialistId == asSpecialist.SpecialistId
            : await families.CanAccessChildAsync(t.ChildId, me.Id);
        return allowed ? (t, Result.Ok) : (null, Result.Denied);
    }

    public async Task<Result> SendAsync(ApplicationUser me, Specialist? asSpecialist, string? threadId, JsonObject input)
    {
        var (t, refused) = await OpenAsync(threadId, me, asSpecialist);
        if (t == null) return refused;
        var id = Str(input, "id");
        if (string.IsNullOrWhiteSpace(id) || id.Length > 64) return Result.Bad("The message could not be read.");
        if (await db.Messages.AnyAsync(m => m.ClientId == id)) return Result.Ok;   // sent already
        var text = Str(input, "text")?.Trim() ?? "";
        if (text.Length is 0 or > MaxMessageLength) return Result.Bad("Write a message between 1 and 2000 characters.");
        if (!SpecialistAvailable(t.Specialist)) return Result.Bad("This specialist is not currently available for messages.");
        if (t.Messages.Count >= MaxMessagesPerThread) return Result.Bad("This conversation has reached its message limit.");

        var care = await db.CareConnections.FirstOrDefaultAsync(c => c.ChildId == t.ChildId && c.SpecialistId == t.SpecialistId);
        string? intro = null;
        if (care?.Status != "active")
        {
            // While a request waits, the parent may send one introduction with it.
            var requestId = Str(SpecialistDirectory.ParseObject(care?.DataJson), "requestId");
            if (asSpecialist != null || care?.Status != "pending" || requestId == null || Str(input, "introRequestId") != requestId ||
                t.Messages.Any(m => m.IntroRequestId == requestId))
                return Result.Bad("Messaging is available after the specialist accepts follow-up.");
            intro = requestId;
        }

        var now = DateTime.UtcNow;
        db.Messages.Add(new Message { ClientId = id, ConversationId = t.ConversationId, UserId = me.Id, Body = text, SentAt = now, IntroRequestId = intro });
        t.UpdatedAt = now;
        MarkRead(t, asSpecialist, me, t.Messages.Count + 1, now);
        await db.SaveChangesAsync();

        if (asSpecialist != null)
            await notices.ForChildAsync(t.Child, "message", "New message from your specialist", me.FullName + " sent a message.",
                "Messages?thread=" + Uri.EscapeDataString(t.ClientId!), me.Id);
        return Result.Ok;
    }

    /// <summary>How many of the family's messages the specialist has not opened (the read marker written by MarkRead).</summary>
    public static int UnreadBySpecialist(Conversation t, Specialist me)
    {
        var key = "specialist:" + me.ClientId;
        var data = SpecialistDirectory.ParseObject(t.DataJson);
        var seen = data["readCounts"]?[key] is JsonValue v && v.TryGetValue<int>(out var n) ? n : 0;
        return t.Messages.OrderBy(m => m.SentAt).ThenBy(m => m.MessageId).Skip(seen).Count(m => m.UserId != me.UserId);
    }

    private static void MarkRead(Conversation t, Specialist? asSpecialist, ApplicationUser me, int count, DateTime when)
    {
        var data = SpecialistDirectory.ParseObject(t.DataJson);
        var key = asSpecialist != null ? "specialist:" + asSpecialist.ClientId : "parent:" + me.Id;
        var readAt = data["readAt"] as JsonObject ?? new JsonObject();
        var readCounts = data["readCounts"] as JsonObject ?? new JsonObject();
        readAt[key] = Stamp(when);
        readCounts[key] = count;
        data["readAt"] = readAt.DeepClone();
        data["readCounts"] = readCounts.DeepClone();
        t.DataJson = data.ToJsonString();
    }

    public async Task<Result> MarkReadAsync(ApplicationUser me, Specialist? asSpecialist, string? threadId)
    {
        var (t, refused) = await OpenAsync(threadId, me, asSpecialist);
        if (t == null) return refused;
        MarkRead(t, asSpecialist, me, t.Messages.Count, DateTime.UtcNow);
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    // Follow-up request lifecycle. The page sends the record it wants; the server works out which step that is
    // and checks the step is allowed for this person from the stored state.
    public async Task<Result> ChangeConnectionAsync(ApplicationUser me, Specialist? asSpecialist, JsonObject input)
    {
        var (t, refused) = await OpenAsync(Str(input, "threadId"), me, asSpecialist);
        if (t == null) return refused;
        if (!SpecialistAvailable(t.Specialist)) return Result.Bad("This specialist is unavailable.");
        var care = await db.CareConnections.FirstOrDefaultAsync(c => c.ChildId == t.ChildId && c.SpecialistId == t.SpecialistId);
        var old = care?.Status;
        var wanted = Str(input, "status");
        var now = DateTime.UtcNow;
        var extra = SpecialistDirectory.ParseObject(care?.DataJson);
        var scopes = input["scopes"] is JsonArray a ? a.Select(x => x?.GetValue<string>()).Where(Scopes.Contains).ToHashSet() : [];
        string op;

        if (asSpecialist == null && wanted == "pending" && old is not ("pending" or "active")) op = "request";
        else if (asSpecialist != null && old == "pending" && wanted is "active" or "declined") op = wanted == "active" ? "accept" : "decline";
        else if (asSpecialist == null && old is "pending" or "active" && wanted == "revoked") op = "revoke";
        else if (asSpecialist == null && old == "active" && wanted == "active") op = "sharing";
        else if (wanted == old) return Result.Ok;   // nothing to change (e.g. only display fields)
        else return Result.Bad("This care request has changed. Reload the conversation.");

        if (op is "request" or "sharing")
        {
            var previous = Str(input, "previousRelationshipSince");
            if (!string.IsNullOrEmpty(previous))
            {
                if (!DateOnly.TryParseExact(previous, "yyyy-MM-dd", out var date) || date > DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)) ||
                    date < t.Child.DateOfBirth)
                    return Result.Bad("Choose a previous follow-up date between the child’s birth and today.");
            }
        }

        if (care == null)
        {
            care = new CareConnection { ChildId = t.ChildId, SpecialistId = t.SpecialistId, UserId = me.Id, Status = "pending", RequestedAt = now };
            db.CareConnections.Add(care);
        }

        switch (op)
        {
            case "request":
                care.Status = "pending"; care.UserId = me.Id; care.RequestedAt = now; care.RespondedAt = null;
                care.ShareObservations = scopes.Contains("observations"); care.ShareActivities = scopes.Contains("activities");
                extra = new JsonObject { ["requestId"] = Str(input, "requestId") is { Length: > 0 and <= 64 } rid ? rid : Guid.NewGuid().ToString() };
                SetSharing(extra, input, care, reset: true, now, me);
                break;
            case "accept":
            case "decline":
                care.Status = op == "accept" ? "active" : "declined"; care.RespondedAt = now;
                extra["acceptedAt"] = op == "accept" ? Stamp(now) : null;
                break;
            case "revoke":
                care.Status = "revoked"; care.ShareObservations = care.ShareActivities = false;
                extra["revokedAt"] = Stamp(now);
                break;
            case "sharing":
                care.ShareObservations = scopes.Contains("observations"); care.ShareActivities = scopes.Contains("activities");
                SetSharing(extra, input, care, reset: false, now, me);
                break;
        }
        care.UpdatedAt = now;
        care.DataJson = extra.ToJsonString();
        await db.SaveChangesAsync();

        var link = "Messages?thread=" + Uri.EscapeDataString(t.ClientId!);
        if (op is "accept" or "decline")
            await notices.ForChildAsync(t.Child, "followup", op == "accept" ? "Follow-up accepted" : "Follow-up request declined",
                t.Specialist.User.FullName + (op == "accept" ? " accepted ongoing follow-up. You can message now." : " is not able to take this follow-up."), link, me.Id);
        return Result.Ok;
    }

    private static void SetSharing(JsonObject extra, JsonObject input, CareConnection care, bool reset, DateTime now, ApplicationUser me)
    {
        var prior = reset ? new JsonObject() : extra["scopeSince"] as JsonObject ?? new JsonObject();
        var times = new JsonObject();
        foreach (var scope in ScopesOf(care)) times[scope] = Str(prior, scope) ?? Stamp(now);
        extra["scopeSince"] = times;
        extra["sharingSince"] = reset ? Stamp(now) : Str(extra, "sharingSince") ?? Stamp(care.RequestedAt);
        extra["allowActivityGuidance"] = Flag(input, "allowActivityGuidance");
        extra["includeEarlierRecords"] = Flag(input, "includeEarlierRecords");
        var previous = Str(input, "previousRelationshipSince");
        extra["previousRelationshipSince"] = string.IsNullOrEmpty(previous) ? null : previous;
        extra["relationshipReportedBy"] = me.Id;
    }

    // The following specialist reviews one entry the family shared.
    public async Task<Result> ReviewAsync(ApplicationUser me, Specialist asSpecialist, JsonObject input)
    {
        var (t, refused) = await OpenAsync(Str(input, "threadId"), me, asSpecialist);
        if (t == null) return refused;
        var care = await db.CareConnections.FirstOrDefaultAsync(c => c.ChildId == t.ChildId && c.SpecialistId == t.SpecialistId);
        if (care?.Status != "active") return Result.Bad("Follow-up is not active.");
        var decision = Str(input, "decision");
        if (!ReviewDecisions.Contains(decision)) return Result.Bad("Choose a review decision.");
        var note = Str(input, "note")?.Trim() ?? "";
        if (note.Length is < 5 or > 3000) return Result.Bad("Write a recommendation between 5 and 3000 characters.");

        // The entry must be one the family shares with this specialist right now.
        var shared = new Dictionary<string, string?>();
        await FillSharedRecordsAsync(shared, asSpecialist);
        var recordId = Str(input, "recordId");
        var records = JsonNode.Parse(shared.GetValueOrDefault("rafiqAgeObservations_" + t.Child.ClientId) ?? "[]") as JsonArray;
        var record = records?.OfType<JsonObject>().FirstOrDefault(r => Str(r, "id") == recordId);
        if (record == null) return Result.Bad("This entry is no longer shared. Reload the follow-up page.");

        var guidance = input["activityGuidance"] as JsonObject;
        if (guidance != null && Str(guidance, "mode") is { } mode && mode != "none")
        {
            if (!Flag(SpecialistDirectory.ParseObject(care.DataJson), "allowActivityGuidance") || !care.ShareActivities)
                return Result.Bad("The family has not allowed specialist guidance to change activity suggestions.");
            if (mode is not ("prefer_skill" or "supported_level" or "pause_activity" or "confirmed_readiness")) return Result.Bad("Choose a valid activity suggestion.");
        }
        else guidance = null;

        var entry = new JsonObject
        {
            ["id"] = Guid.NewGuid().ToString(), ["threadId"] = t.ClientId, ["childId"] = t.Child.ClientId,
            ["specialistId"] = asSpecialist.ClientId, ["specialistName"] = me.FullName, ["recordId"] = recordId,
            ["recordFingerprint"] = Str(input, "recordFingerprint"), ["recordType"] = Str(record, "type"),
            ["recordTitle"] = Str(record, "activityTitle") ?? "Parent observation", ["decision"] = decision, ["note"] = note,
            ["activityGuidance"] = guidance?.DeepClone(), ["createdAt"] = Stamp(DateTime.UtcNow)
        };
        var data = SpecialistDirectory.ParseObject(t.DataJson);
        var list = data["reviews"] as JsonArray ?? new JsonArray();
        if (list.Count >= 500) return Result.Bad("Too many reviews on this conversation.");
        list.Add(entry);
        data["reviews"] = list.DeepClone();
        t.DataJson = data.ToJsonString();
        await db.SaveChangesAsync();
        await notices.ForChildAsync(t.Child, "child", "Your specialist reviewed a shared entry", "Open the family conversation to read the recommendation.",
            "Messages?thread=" + Uri.EscapeDataString(t.ClientId!), me.Id);
        return Result.Ok;
    }
}
