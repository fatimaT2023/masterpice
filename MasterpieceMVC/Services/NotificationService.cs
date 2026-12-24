using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// Family notifications ("rafiqNotifications" in the page scripts).
// A notice about a child reaches everyone who may open the child; a notice about a family reaches its members;
// any other notice belongs to one account. Each person marks it read for themselves only.
// The server writes the notices that come from someone else's action (a specialist's message, decision or report);
// family members' own pages may add notices about their own children (e.g. "Health record updated").
public class NotificationService(ApplicationDbContext db, FamilyService families)
{
    public const int MaxServed = 200;
    private static readonly string[] Types =
        ["message", "followup", "booking", "cancelled", "subscription", "child", "report", "payment", "family", "support", "general"];

    private static string? Str(JsonObject? o, string key) =>
        o?[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    private static string Stamp(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToString("o");
    private static string Clip(string? s, int max) => (s ?? "").Trim() is var t && t.Length > max ? t[..max] : (s ?? "").Trim();

    // A notice for every family member who can open this child (the actor sees it as already read).
    public async Task ForChildAsync(Child child, string type, string title, string message, string? link, string? actorUserId)
    {
        var data = new JsonObject { ["readBy"] = new JsonObject() };
        if (actorUserId != null) ((JsonObject)data["readBy"]!)[actorUserId] = true;
        db.Notifications.Add(new Notification
        {
            ClientId = "n_" + Guid.NewGuid().ToString("N"), Type = type, ChildId = child.ChildId, Title = Clip(title, 200),
            Body = Clip(message, 1000), Link = link, UserId = actorUserId ?? child.Family?.UserId ?? (await db.Families.Where(f => f.FamilyId == child.FamilyId).Select(f => f.UserId).FirstAsync()),
            DataJson = data.ToJsonString()
        });
        await db.SaveChangesAsync();
    }

    // A notice for one account only (e.g. a reply from the support team).
    public async Task ForUserAsync(string userId, string type, string title, string message, string? link)
    {
        db.Notifications.Add(new Notification
        {
            ClientId = "n_" + Guid.NewGuid().ToString("N"), Type = type, Title = Clip(title, 200), Body = Clip(message, 1000), Link = link,
            UserId = userId, DataJson = new JsonObject { ["ownerId"] = userId, ["readBy"] = new JsonObject() }.ToJsonString()
        });
        await db.SaveChangesAsync();
    }

    private async Task<List<string>> MyFamilyClientIdsAsync(string userId)
    {
        var owners = await db.Families.Where(f => f.UserId == userId || db.FamilyMembers.Any(m => m.FamilyId == f.FamilyId && m.UserId == userId))
            .Select(f => f.UserId).ToListAsync();
        return owners.Select(o => FamilyService.FamilyPrefix + o).ToList();
    }

    private async Task<IQueryable<Notification>> VisibleAsync(string userId)
    {
        var familyIds = await MyFamilyClientIdsAsync(userId);
        var children = families.AccessibleChildren(userId).Select(c => c.ChildId);
        var ids = db.Notifications.Where(n => (n.ChildId != null && children.Contains(n.ChildId.Value)) || (n.ChildId == null && n.UserId == userId))
            .Select(n => n.NotificationId);
        foreach (var f in familyIds)
        {
            var marker = "\"familyId\":\"" + f + "\"";
            ids = ids.Union(db.Notifications.Where(n => n.ChildId == null && n.DataJson != null && n.DataJson.Contains(marker)).Select(n => n.NotificationId));
        }
        return db.Notifications.Where(n => ids.Contains(n.NotificationId));
    }

    public async Task FillAsync(Dictionary<string, string?> data, ApplicationUser me)
    {
        var list = await (await VisibleAsync(me.Id)).AsNoTracking().Include(n => n.Child)
            .OrderByDescending(n => n.CreatedAt).Take(MaxServed).ToListAsync();
        var result = new JsonArray();
        foreach (var n in list)
        {
            var o = SpecialistDirectory.ParseObject(n.DataJson);
            o["id"] = n.ClientId ?? "n" + n.NotificationId;
            o["type"] = n.Type ?? "general";
            o["title"] = n.Title;
            o["message"] = n.Body ?? "";
            o["link"] = PageLinks.Current(n.Link);
            o["createdAt"] = Stamp(n.CreatedAt);
            if (n.Child != null) o["childId"] = n.Child.ClientId;
            o["readBy"] ??= new JsonObject();
            o["read"] = false;
            result.Add(o);
        }
        data["rafiqNotifications"] = result.ToJsonString();
        data["rafiqNotificationPreferences_" + me.Id] = SpecialistDirectory.ParseObject(me.PreferencesJson)["notifications"]?.ToJsonString();
    }

    public record Result(int Status, string? Message)
    {
        public static readonly Result Ok = new(200, null);
        public static Result Bad(string m) => new(400, m);
        public static readonly Result Denied = new(403, "Not allowed.");
    }

    // A family member's page adds a notice or marks one read.
    public async Task<Result> SaveAsync(ApplicationUser me, JsonObject input)
    {
        var id = Str(input, "id");
        if (string.IsNullOrWhiteSpace(id) || id.Length > 64) return Result.Bad("The notification could not be read.");
        var existing = await db.Notifications.FirstOrDefaultAsync(n => n.ClientId == id);
        var mineRead = input["readBy"] is JsonObject rb && rb[me.Id] is JsonValue rv && rv.TryGetValue<bool>(out var r) && r;

        if (existing != null)
        {
            if (!await (await VisibleAsync(me.Id)).AnyAsync(n => n.NotificationId == existing.NotificationId)) return Result.Denied;
            var stored = SpecialistDirectory.ParseObject(existing.DataJson);
            var readBy = stored["readBy"] as JsonObject ?? new JsonObject();
            if (mineRead) readBy[me.Id] = true; else readBy.Remove(me.Id);
            stored["readBy"] = readBy.DeepClone();
            existing.DataJson = stored.ToJsonString();
            if (existing.UserId == me.Id && existing.ChildId == null) existing.IsRead = mineRead;
            await db.SaveChangesAsync();
            return Result.Ok;
        }

        // New notice from the family's own page: about a child they can open, a family they belong to, or themselves.
        var type = Str(input, "type") ?? "general";
        if (!Types.Contains(type)) type = "general";
        var title = Clip(Str(input, "title"), 200);
        if (title.Length == 0) return Result.Bad("The notification needs a title.");
        int? childId = null;
        var data = new JsonObject();
        if (Str(input, "childId") is { Length: > 0 } childClientId)
        {
            var child = await db.Children.FirstOrDefaultAsync(c => c.ClientId == childClientId);
            if (child == null || !await families.CanAccessChildAsync(child.ChildId, me.Id)) return Result.Denied;
            childId = child.ChildId;
        }
        else if (Str(input, "familyId") is { Length: > 0 } familyId)
        {
            if (!(await MyFamilyClientIdsAsync(me.Id)).Contains(familyId)) return Result.Denied;
            data["familyId"] = familyId;
        }
        else data["ownerId"] = me.Id;
        if (Str(input, "specialistId") != null) return Result.Ok;   // notices for specialists come from the server only
        var link = Str(input, "link");
        if (link != null && (link.Length > 300 || link.Contains("//") || link.StartsWith("javascript", StringComparison.OrdinalIgnoreCase))) link = null;
        data["readBy"] = new JsonObject { [me.Id] = mineRead };
        data["createdBy"] = me.Id;
        db.Notifications.Add(new Notification
        {
            ClientId = id, Type = type, ChildId = childId, Title = title, Body = Clip(Str(input, "message"), 1000), Link = link,
            UserId = me.Id, IsRead = mineRead, DataJson = data.ToJsonString()
        });
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    public async Task<Result> SavePreferencesAsync(ApplicationUser me, string? json)
    {
        if (json != null && json.Length > 4000) return Result.Bad("Too long.");
        JsonObject? prefs = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { prefs = JsonNode.Parse(json) as JsonObject; } catch { }
            if (prefs == null) return Result.Bad("The settings could not be read.");
            foreach (var (k, v) in prefs.ToList())
                if (v is not JsonValue jv || !jv.TryGetValue<bool>(out _)) prefs.Remove(k);
        }
        var user = await db.Users.FirstAsync(u => u.Id == me.Id);
        var doc = SpecialistDirectory.ParseObject(user.PreferencesJson);
        doc["notifications"] = prefs;
        user.PreferencesJson = doc.ToJsonString();
        await db.SaveChangesAsync();
        return Result.Ok;
    }
}
