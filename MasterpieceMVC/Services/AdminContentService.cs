using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// What the administrator manages on the AI governance and content pages.
//  - rafiqAIKnowledgeBase -> AiKnowledgeEntries, rafiqAISafetyRules -> AiSafetyRules. The assistant
//    (AiAssistantService) reads the active rows: knowledge goes into its instructions, safety rules answer first.
//  - The content lists (age groups, milestones, screening, challenges, educational content) are kept as one
//    JSON document each in AppSettings ("content:<key>").
// The pages save a whole list at a time, so an entry removed on the page is removed here too.
public class AdminContentService(ApplicationDbContext db)
{
    public const string KnowledgeKey = "rafiqAIKnowledgeBase", SafetyKey = "rafiqAISafetyRules";
    public static readonly string[] ContentKeys =
        ["rafiqContentAgeGroups", "rafiqContentMilestones", "rafiqContentScreening", "rafiqContentChallenges", "rafiqEducationalContent"];
    public const int MaxEntries = 300, MaxContentLength = 400_000;
    private static readonly string[] KnowledgeColumns = ["id", "title", "category", "ageGroup", "content", "sourceLabel", "status", "createdAt", "updatedAt"];
    private static readonly string[] SafetyColumns = ["id", "title", "severity", "triggerTerms", "action", "response", "status", "createdAt", "updatedAt"];

    public record Result(int Status, string? Message)
    {
        public static readonly Result Ok = new(200, null);
        public static Result Bad(string m) => new(400, m);
    }

    private static string? Str(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    private static string Stamp(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToString("o");
    private static DateTime When(JsonObject o, string key, DateTime fallback) =>
        DateTime.TryParse(Str(o, key), null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d) ? d : fallback;
    private static string? Clip(string? s, int max) => s == null ? null : (s = s.Trim()).Length > max ? s[..max] : s;
    private static JsonObject Rest(JsonObject o, string[] columns)
    {
        var rest = (JsonObject)o.DeepClone();
        foreach (var c in columns) rest.Remove(c);
        return rest;
    }

    // ---------------- serving ----------------

    // A list that was never saved is served as null, so the page writes its starting entries (which are then saved).
    public async Task FillAsync(Dictionary<string, string?> data)
    {
        var knowledge = await db.AiKnowledgeEntries.AsNoTracking().OrderBy(k => k.EntryId).ToListAsync();
        var safety = await db.AiSafetyRules.AsNoTracking().OrderBy(r => r.RuleId).ToListAsync();
        var saved = await db.AppSettings.AsNoTracking().Where(s => s.SettingKey.StartsWith("content:") || s.SettingKey.StartsWith("ai:saved:")).ToListAsync();

        data[KnowledgeKey] = knowledge.Count == 0 && !saved.Any(s => s.SettingKey == "ai:saved:" + KnowledgeKey) ? null : new JsonArray(knowledge.Select(k =>
        {
            var o = SpecialistDirectory.ParseObject(k.DataJson);
            o["id"] = k.ClientId ?? "knowledge_" + k.EntryId; o["title"] = k.Title; o["category"] = k.Category; o["ageGroup"] = k.AgeGroup ?? "all";
            o["content"] = k.Content; o["sourceLabel"] = k.SourceLabel; o["status"] = k.IsActive ? "active" : "inactive";
            o["createdAt"] = Stamp(k.CreatedAt); o["updatedAt"] = Stamp(k.UpdatedAt);
            return (JsonNode)o;
        }).ToArray()).ToJsonString();

        data[SafetyKey] = safety.Count == 0 && !saved.Any(s => s.SettingKey == "ai:saved:" + SafetyKey) ? null : new JsonArray(safety.Select(r =>
        {
            var o = SpecialistDirectory.ParseObject(r.DataJson);
            o["id"] = r.ClientId ?? "safety_" + r.RuleId; o["title"] = r.Title ?? r.TriggerText; o["severity"] = r.Severity;
            o["triggerTerms"] = new JsonArray(Terms(r.TriggerText).Select(t => (JsonNode)t).ToArray());
            o["action"] = r.Action; o["response"] = r.Response; o["status"] = r.IsActive ? "active" : "inactive";
            o["createdAt"] = Stamp(r.CreatedAt); o["updatedAt"] = Stamp(r.UpdatedAt);
            return (JsonNode)o;
        }).ToArray()).ToJsonString();

        foreach (var key in ContentKeys) data[key] = saved.FirstOrDefault(s => s.SettingKey == "content:" + key)?.Value;
    }

    public static string[] Terms(string? triggerText) =>
        (triggerText ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static JsonArray? ParseList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > MaxContentLength) return null;
        try { return JsonNode.Parse(json) as JsonArray; } catch { return null; }
    }

    // Returns false the first time (the page saving its starting entries), so that is not logged as an admin change.
    private async Task<bool> MarkAiSavedAsync(string list, string adminId)
    {
        if (await db.AppSettings.FindAsync("ai:saved:" + list) != null) return true;
        db.AppSettings.Add(new AppSetting { SettingKey = "ai:saved:" + list, Value = "true", UpdatedByUserId = adminId });
        return false;
    }

    private void Log(string adminId, string action, string reason) =>
        db.AdminActions.Add(new AdminAction { ActionType = action, Reason = Clip(reason, 500), UserId = adminId });

    // ---------------- knowledge base ----------------

    public async Task<Result> SaveKnowledgeAsync(ApplicationUser admin, string? json)
    {
        if (ParseList(json) is not { } list) return Result.Bad("The knowledge list could not be read.");
        if (list.Count > MaxEntries) return Result.Bad($"Keep the knowledge base under {MaxEntries} entries.");
        var rows = await db.AiKnowledgeEntries.ToListAsync();
        var keep = new HashSet<string>();
        var now = DateTime.UtcNow;
        foreach (var item in list.OfType<JsonObject>())
        {
            var id = Str(item, "id");
            var title = Clip(Str(item, "title"), 200);
            var content = Clip(Str(item, "content"), 4000);
            if (id is not { Length: > 0 and <= 64 } || string.IsNullOrEmpty(title) || string.IsNullOrEmpty(content))
                return Result.Bad("Each knowledge entry needs a title and content (up to 4000 characters).");
            if (!keep.Add(id)) continue;
            var row = rows.FirstOrDefault(r => r.ClientId == id);
            if (row == null) db.AiKnowledgeEntries.Add(row = new AiKnowledgeEntry { ClientId = id, UserId = admin.Id, CreatedAt = When(item, "createdAt", now) });
            var changed = row.Title != title || row.Content != content || row.IsActive != (Str(item, "status") != "inactive");
            row.Title = title; row.Content = content; row.Audience = "parents";
            row.Category = Clip(Str(item, "category"), 60); row.AgeGroup = Clip(Str(item, "ageGroup"), 20); row.SourceLabel = Clip(Str(item, "sourceLabel"), 200);
            row.IsActive = Str(item, "status") != "inactive";
            row.DataJson = Clip(Rest(item, KnowledgeColumns).ToJsonString(), 4000);
            if (changed) { row.UpdatedAt = now; row.UserId = admin.Id; }
        }
        var removed = rows.Where(r => r.ClientId == null || !keep.Contains(r.ClientId)).ToList();
        db.AiKnowledgeEntries.RemoveRange(removed);
        if (await MarkAiSavedAsync(KnowledgeKey, admin.Id)) Log(admin.Id, "ai-knowledge-updated", $"{keep.Count} entries, {removed.Count} removed");
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    // ---------------- safety rules ----------------

    private static readonly string[] Severities = ["warning", "critical"];
    private static readonly string[] Actions = ["professional", "urgent_support", "emergency"];

    public async Task<Result> SaveSafetyAsync(ApplicationUser admin, string? json)
    {
        if (ParseList(json) is not { } list) return Result.Bad("The safety rules could not be read.");
        if (list.Count > MaxEntries) return Result.Bad($"Keep the safety rules under {MaxEntries} entries.");
        var rows = await db.AiSafetyRules.ToListAsync();
        var keep = new HashSet<string>();
        var now = DateTime.UtcNow;
        foreach (var item in list.OfType<JsonObject>())
        {
            var id = Str(item, "id");
            var terms = (item["triggerTerms"] as JsonArray ?? [])
                .Select(t => t is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "")
                .Where(t => t.Length >= 3 && t.Length <= 100 && !t.Contains('\n')).Distinct(StringComparer.OrdinalIgnoreCase).Take(30).ToList();
            var response = Clip(Str(item, "response"), 2000);
            if (id is not { Length: > 0 and <= 64 } || terms.Count == 0 || string.IsNullOrEmpty(response))
                return Result.Bad("Each safety rule needs at least one trigger phrase (3–100 characters) and a response.");
            if (!keep.Add(id)) continue;
            var row = rows.FirstOrDefault(r => r.ClientId == id);
            if (row == null) db.AiSafetyRules.Add(row = new AiSafetyRule { ClientId = id, UserId = admin.Id, CreatedAt = When(item, "createdAt", now) });
            var trigger = string.Join("\n", terms);
            var severity = Str(item, "severity") is { } sv && Severities.Contains(sv) ? sv : "warning";
            var action = Str(item, "action") is { } av && Actions.Contains(av) ? av : "professional";
            var active = Str(item, "status") != "inactive";
            var changed = row.TriggerText != trigger || row.Response != response || row.Severity != severity || row.Action != action || row.IsActive != active;
            row.TriggerText = trigger; row.Response = response; row.Severity = severity; row.Action = action; row.IsActive = active;
            row.Title = Clip(Str(item, "title"), 200);
            row.DataJson = Clip(Rest(item, SafetyColumns).ToJsonString(), 4000);
            if (changed) { row.UpdatedAt = now; row.UserId = admin.Id; }
        }
        var removed = rows.Where(r => r.ClientId == null || !keep.Contains(r.ClientId)).ToList();
        db.AiSafetyRules.RemoveRange(removed);
        if (await MarkAiSavedAsync(SafetyKey, admin.Id)) Log(admin.Id, "ai-safety-updated", $"{keep.Count} rules, {removed.Count} removed");
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    // ---------------- content lists ----------------

    public async Task<Result> SaveContentAsync(ApplicationUser admin, string? key, string? json)
    {
        if (key == null || !ContentKeys.Contains(key)) return Result.Bad("Unknown content list.");
        if (string.IsNullOrWhiteSpace(json)) json = null;
        if (json != null)
        {
            if (json.Length > MaxContentLength) return Result.Bad("This content list is too large.");
            try { if (JsonNode.Parse(json) is not (JsonArray or JsonObject)) return Result.Bad("The content could not be read."); }
            catch { return Result.Bad("The content could not be read."); }
        }
        var settingKey = "content:" + key;
        var setting = await db.AppSettings.FindAsync(settingKey);
        if (setting == null) db.AppSettings.Add(setting = new AppSetting { SettingKey = settingKey });
        if (setting.Value == json) return Result.Ok;
        var first = setting.Value == null;
        setting.Value = json;
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedByUserId = admin.Id;
        if (!first) Log(admin.Id, "content-updated", key);
        await db.SaveChangesAsync();
        return Result.Ok;
    }
}
