using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// "Ask Rafiq": the parent assistant.
//  - Each parent's chat about a child is private to that parent and kept in AiChatMessages.
//  - The daily question allowance comes from the family plan (Plan.DailyActivities) and is counted here,
//    so clearing the browser does not reset it.
//  - Safety rules (built-in emergency words + the admin's AiSafetyRules) answer before any model is asked.
//  - The question goes to the Ollama server with the admin's knowledge entries and the site's specialties;
//    the models in Ai:Models are tried in order. If none answers, the page falls back to its built-in answers.
//  - Only the child's first name and age are sent to the model: no family names, e-mails or other records.
public partial class AiAssistantService(ApplicationDbContext db, FamilyService families, IHttpClientFactory http,
    IConfiguration config, ILogger<AiAssistantService> log)
{
    public const string ChatPrefix = "rafiqChat_";
    public const int MaxQuestion = 1000;
    public const int MaxStored = 4000;
    private const int HistoryTurns = 6;

    private static readonly string[] EmergencyWords =
    [
        "not breathing", "can't breathe", "cannot breathe", "unconscious", "seizure", "convulsion", "choking", "poison",
        "overdose", "collapsed", "suicide", "لا يتنفس", "ما بيتنفس", "مش قادر يتنفس", "فاقد الوعي", "تشنج", "اختناق", "تسمم", "ابتلع"
    ];
    private const string EmergencyAnswer =
        "This may require urgent medical attention. Rafiq cannot safely assess an emergency through chat. Please seek urgent medical care or contact local emergency services (911 in Jordan) if your child may be in immediate danger.\n\n" +
        "قد تحتاج هذه الحالة إلى رعاية طبية عاجلة. رفيق لا يستطيع تقييم حالة طارئة عبر المحادثة. توجّهوا فوراً لأقرب طوارئ أو اتصلوا على 911.";

    public record Answer(int Status, string? Message, string? Text = null, string? Source = null, int Remaining = 0, bool Emergency = false);

    private static string Stamp(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToString("o");
    public static string ChatKey(string userId, string childClientId) => ChatPrefix + userId + "_" + childClientId;

    private static DateTime JordanNow()
    {
        try { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman")); }
        catch { return DateTime.UtcNow.AddHours(3); }
    }

    // ---------- allowance ----------

    public async Task<int> DailyLimitAsync(int familyId)
    {
        var active = await families.ActiveSubscriptionAsync(familyId);
        if (active != null) return active.Plan.DailyActivities;
        return await db.Plans.Where(p => p.MonthlyPrice == 0).Select(p => (int?)p.DailyActivities).FirstOrDefaultAsync() ?? 3;
    }

    // Questions asked today by anyone in the family (the allowance is per family).
    public async Task<int> UsedTodayAsync(int familyId)
    {
        var local = JordanNow();
        var start = DateTime.SpecifyKind(local.Date, DateTimeKind.Unspecified) - (local - DateTime.UtcNow);
        return await db.AiChatMessages.CountAsync(m => m.Sender == "user" && m.Source == "question" && m.CreatedAt >= start &&
            m.Child != null && m.Child.FamilyId == familyId);
    }

    // ---------- page data ----------

    public async Task FillAsync(Dictionary<string, string?> data, ApplicationUser me, IReadOnlyCollection<Child> children)
    {
        var ids = children.Select(c => c.ChildId).ToList();
        var rows = await db.AiChatMessages.AsNoTracking().Where(m => m.UserId == me.Id && m.ChildId != null && ids.Contains(m.ChildId.Value))
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.AiMessageId).ToListAsync();
        foreach (var c in children)
        {
            var list = new JsonArray();
            foreach (var m in rows.Where(r => r.ChildId == c.ChildId && r.Content.Length > 0))
                list.Add(new JsonObject
                {
                    ["id"] = m.ClientId ?? "a" + m.AiMessageId, ["sender"] = m.Sender, ["text"] = m.Content,
                    ["time"] = JordanTime(m.CreatedAt), ["createdAt"] = Stamp(m.CreatedAt), ["source"] = m.Source
                });
            data[ChatKey(me.Id, c.ClientId)] = list.ToJsonString();
        }

        // Today's usage per family, in the shape the membership script reads ("family_<owner>|yyyy-MM-dd").
        var usage = new JsonObject();
        var today = JordanNow().ToString("yyyy-MM-dd");
        foreach (var family in children.Select(c => c.Family).Where(f => f != null).DistinctBy(f => f.FamilyId))
            usage[FamilyService.FamilyClientId(family) + "|" + today] = await UsedTodayAsync(family.FamilyId);
        data["rafiqAIUsage"] = usage.ToJsonString();
    }

    private static string JordanTime(DateTime utc)
    {
        try { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman")).ToString("h:mm tt"); }
        catch { return utc.AddHours(3).ToString("h:mm tt"); }
    }

    // ---------- asking ----------

    public async Task<Answer> AskAsync(ApplicationUser me, Child child, string? questionId, string? replyId, string? question, CancellationToken cancel)
    {
        var text = (question ?? "").Trim();
        if (text.Length is 0 or > MaxQuestion) return new Answer(400, "Write a question of up to 1000 characters.");
        if (!ValidId(questionId) || !ValidId(replyId) || questionId == replyId) return new Answer(400, "The question could not be read.");
        if (await db.AiChatMessages.AnyAsync(m => m.ClientId == questionId || m.ClientId == replyId)) return new Answer(400, "This question was already sent.");

        // Safety first: emergencies and the admin's rules are answered without asking a model or using the allowance.
        var rule = await SafetyAnswerAsync(text);
        if (rule != null)
        {
            Store(me, child, questionId!, "user", text, null);
            Store(me, child, replyId!, "ai", rule.Value.Text, "safety");
            await db.SaveChangesAsync();
            return new Answer(200, null, rule.Value.Text, "safety", await RemainingAsync(child.FamilyId), rule.Value.Emergency);
        }

        var limit = await DailyLimitAsync(child.FamilyId);
        if (await UsedTodayAsync(child.FamilyId) >= limit)
            return new Answer(429, limit > 3
                ? "You have used your " + limit + " questions for today. Your allowance resets tomorrow."
                : "You have used your " + limit + " free questions today. Plus includes up to 30 questions per day.");

        // The question counts once it is accepted, whether a model or the built-in answers reply.
        Store(me, child, questionId!, "user", text, "question");
        await db.SaveChangesAsync();

        var history = await db.AiChatMessages.AsNoTracking()
            .Where(m => m.UserId == me.Id && m.ChildId == child.ChildId && m.ClientId != questionId)
            .OrderByDescending(m => m.CreatedAt).Take(HistoryTurns).ToListAsync();
        history.Reverse();

        var (reply, model) = await AskModelsAsync(await SystemPromptAsync(child), history, text, cancel);
        var remaining = await RemainingAsync(child.FamilyId);
        if (reply == null) return new Answer(200, null, null, null, remaining);   // page uses its built-in answer

        Store(me, child, replyId!, "ai", reply, model);
        await db.SaveChangesAsync();
        return new Answer(200, null, reply, model, remaining);
    }

    private async Task<int> RemainingAsync(int familyId) =>
        Math.Max(0, await DailyLimitAsync(familyId) - await UsedTodayAsync(familyId));

    private static bool ValidId(string? id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 64;

    private void Store(ApplicationUser me, Child child, string id, string sender, string text, string? source) =>
        db.AiChatMessages.Add(new AiChatMessage
        {
            ClientId = id, Sender = sender, Content = text.Length > MaxStored ? text[..MaxStored] : text, Source = source,
            UserId = me.Id, ChildId = child.ChildId, CreatedAt = DateTime.UtcNow
        });

    private async Task<(string Text, bool Emergency)?> SafetyAnswerAsync(string question)
    {
        var lower = question.ToLowerInvariant();
        if (EmergencyWords.Any(w => lower.Contains(w))) return (EmergencyAnswer, true);
        var rules = await db.AiSafetyRules.AsNoTracking().Where(r => r.IsActive).ToListAsync();
        // Each rule holds one trigger phrase per line (admin AI governance page).
        var hit = rules.FirstOrDefault(r => AdminContentService.Terms(r.TriggerText).Any(t => lower.Contains(t.ToLowerInvariant())));
        return hit == null ? null : (hit.Response, hit.Severity is "critical" or "high" || hit.Action is "emergency" or "urgent_support");
    }

    private async Task<string> SystemPromptAsync(Child child)
    {
        var today = DateOnly.FromDateTime(JordanNow());
        var months = (today.Year - child.DateOfBirth.Year) * 12 + today.Month - child.DateOfBirth.Month - (today.Day < child.DateOfBirth.Day ? 1 : 0);
        var firstName = child.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "the child";
        var specialties = await db.Specialties.AsNoTracking().OrderBy(s => s.SpecialtyId).Select(s => s.NameEn + " (" + s.NameAr + ")").ToListAsync();
        var knowledge = await db.AiKnowledgeEntries.AsNoTracking().Where(k => k.IsActive && (k.Audience == "" || k.Audience == "all" || k.Audience == "parent" || k.Audience == "parents"))
            .OrderBy(k => k.EntryId).Select(k => new { k.Title, k.Content }).ToListAsync();
        var facts = string.Join("\n", knowledge.Select(k => "- " + k.Title + ": " + k.Content));
        if (facts.Length > 6000) facts = facts[..6000];

        return $"""
            You are "Rafiq", a warm assistant for parents of young children (0–6 years) on the RAFIQ platform in Jordan.
            Answer in the same language the parent writes in (Arabic, including Levantine/Jordanian dialect, or English).
            Write plain text only: no Markdown, no ** or # symbols. Use a simple numbered list for steps.
            Keep answers short and practical: a short reassurance or explanation, then 2–4 simple steps the family can try at home.
            Rules:
            - You do not diagnose and you do not prescribe medicines or doses. You may describe what is common at an age.
            - When something sounds worrying, or the parent is unsure, suggest booking the right specialist on RAFIQ.
              The specialties on RAFIQ are: {string.Join(", ", specialties)}.
              Match the concern to the right one (for example: speech or late talking → Speech & Language; movement and daily skills → Occupational Therapy).
            - For any danger sign (breathing problems, seizures, poisoning, injury, high fever in a baby) tell them to seek emergency care now.
            - Never ask for or repeat personal details. Do not invent facts about the platform.
            Child: {firstName}, {months} months old.
            {(facts.Length > 0 ? "Platform guidance written by the RAFIQ team (prefer it over your own knowledge):\n" + facts : "")}
            """;
    }

    [GeneratedRegex("<think>.*?</think>", RegexOptions.Singleline)]
    private static partial Regex ThinkBlock();

    private async Task<(string? Text, string? Model)> AskModelsAsync(string system, List<AiChatMessage> history, string question, CancellationToken cancel)
    {
        var url = (config["Ai:OllamaUrl"] ?? "http://localhost:11434").TrimEnd('/') + "/api/chat";
        var models = config.GetSection("Ai:Models").Get<string[]>() ?? [];
        var timeout = TimeSpan.FromSeconds(config.GetValue("Ai:TimeoutSeconds", 90));
        var maxTokens = config.GetValue("Ai:MaxAnswerTokens", 600);

        var messages = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = system } };
        foreach (var m in history)
            messages.Add(new JsonObject { ["role"] = m.Sender == "user" ? "user" : "assistant", ["content"] = m.Content });
        messages.Add(new JsonObject { ["role"] = "user", ["content"] = question });

        var client = http.CreateClient("ollama");
        foreach (var model in models.Where(m => !string.IsNullOrWhiteSpace(m)))
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(timeout);
            try
            {
                var body = new JsonObject
                {
                    ["model"] = model, ["stream"] = false, ["think"] = false, ["messages"] = messages.DeepClone(),
                    ["options"] = new JsonObject { ["num_predict"] = maxTokens, ["temperature"] = 0.4 }
                };
                using var response = await client.PostAsJsonAsync(url, body, limit.Token);
                if (!response.IsSuccessStatusCode)
                {
                    log.LogWarning("Ollama model {Model} answered {Status}", model, (int)response.StatusCode);
                    continue;
                }
                var json = await response.Content.ReadFromJsonAsync<JsonObject>(limit.Token);
                var text = ThinkBlock().Replace(json?["message"]?["content"]?.GetValue<string>() ?? "", "").Replace("**", "").Trim();
                if (text.Length > 0) return (text.Length > MaxStored ? text[..MaxStored] : text, model);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or OperationCanceledException or System.Text.Json.JsonException)
            {
                if (cancel.IsCancellationRequested) break;
                log.LogWarning("Ollama model {Model} did not answer: {Error}", model, e.Message);
            }
        }
        return (null, null);
    }

    // ---------- shared by the AI tools (AiToolsService) ----------

    public static int AgeMonths(Child child)
    {
        var today = DateOnly.FromDateTime(JordanNow());
        return Math.Max(0, (today.Year - child.DateOfBirth.Year) * 12 + today.Month - child.DateOfBirth.Month - (today.Day < child.DateOfBirth.Day ? 1 : 0));
    }

    public static string FirstName(Child child) =>
        child.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "the child";

    // The admin's knowledge entries for an audience ("parent" or "specialist"), as short lines for a prompt.
    public async Task<string> KnowledgeAsync(string audience)
    {
        var plural = audience + "s";
        var rows = await db.AiKnowledgeEntries.AsNoTracking()
            .Where(k => k.IsActive && (k.Audience == "" || k.Audience == "all" || k.Audience == audience || k.Audience == plural))
            .OrderBy(k => k.EntryId).Select(k => new { k.Title, k.Content }).ToListAsync();
        var facts = string.Join("\n", rows.Select(k => "- " + k.Title + ": " + k.Content));
        return facts.Length > 4000 ? facts[..4000] : facts;
    }

    // Asks the models in order for an answer that follows a JSON schema (Ollama structured output).
    // Returns null when no model gave a readable answer; the caller decides the fallback.
    public async Task<(JsonObject? Json, string? Model)> AskJsonAsync(string system, string user, JsonObject schema, int maxTokens, CancellationToken cancel)
    {
        var url = (config["Ai:OllamaUrl"] ?? "http://localhost:11434").TrimEnd('/') + "/api/chat";
        var models = config.GetSection("Ai:Models").Get<string[]>() ?? [];
        var timeout = TimeSpan.FromSeconds(config.GetValue("Ai:TimeoutSeconds", 90));
        var client = http.CreateClient("ollama");
        foreach (var model in models.Where(m => !string.IsNullOrWhiteSpace(m)))
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(timeout);
            try
            {
                var body = new JsonObject
                {
                    ["model"] = model, ["stream"] = false, ["think"] = false, ["format"] = schema.DeepClone(),
                    ["messages"] = new JsonArray
                    {
                        new JsonObject { ["role"] = "system", ["content"] = system },
                        new JsonObject { ["role"] = "user", ["content"] = user }
                    },
                    ["options"] = new JsonObject { ["num_predict"] = maxTokens, ["temperature"] = 0.3 }
                };
                using var response = await client.PostAsJsonAsync(url, body, limit.Token);
                if (!response.IsSuccessStatusCode)
                {
                    log.LogWarning("Ollama model {Model} answered {Status}", model, (int)response.StatusCode);
                    continue;
                }
                var json = await response.Content.ReadFromJsonAsync<JsonObject>(limit.Token);
                var text = ThinkBlock().Replace(json?["message"]?["content"]?.GetValue<string>() ?? "", "").Trim();
                if (JsonNode.Parse(text) is JsonObject result) return (result, model);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or OperationCanceledException or System.Text.Json.JsonException or InvalidOperationException)
            {
                if (cancel.IsCancellationRequested) break;
                log.LogWarning("Ollama model {Model} did not give a structured answer: {Error}", model, e.Message);
            }
        }
        return (null, null);
    }

    // ---------- the chat itself ----------

    // Messages the page keeps on its own (emergency replies and the built-in answers when no model answered).
    public async Task<Answer> SaveLocalAsync(ApplicationUser me, Child child, JsonObject message)
    {
        var id = message["id"]?.GetValue<string>();
        var sender = message["sender"]?.GetValue<string>();
        var text = message["text"]?.GetValue<string>()?.Trim() ?? "";
        if (!ValidId(id) || sender is not ("user" or "ai") || text.Length is 0 or > MaxStored) return new Answer(400, "The message could not be read.");
        if (sender == "user" && text.Length > MaxQuestion) return new Answer(400, "Write a question of up to 1000 characters.");
        if (await db.AiChatMessages.AnyAsync(m => m.ClientId == id)) return new Answer(200, null);
        Store(me, child, id!, sender!, text, sender == "ai" ? "rules" : null);
        await db.SaveChangesAsync();
        return new Answer(200, null);
    }

    public async Task ClearAsync(ApplicationUser me, Child child)
    {
        // Clearing hides the conversation; the questions still count towards today's allowance.
        var rows = await db.AiChatMessages.Where(m => m.UserId == me.Id && m.ChildId == child.ChildId).ToListAsync();
        var today = JordanNow().Date - (JordanNow() - DateTime.UtcNow);
        db.AiChatMessages.RemoveRange(rows.Where(r => !(r.Source == "question" && r.CreatedAt >= today)));
        foreach (var r in rows.Where(r => r.Source == "question" && r.CreatedAt >= today)) { r.Sender = "user"; r.Content = ""; r.ClientId = null; }
        await db.SaveChangesAsync();
    }
}
