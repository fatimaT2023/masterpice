using System.Net.Mail;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Result = MasterpieceMVC.Services.AdminPeopleService.Result;

namespace MasterpieceMVC.Services;

public record Topic(int Id, string Title, string Content, string Audience, bool On, DateTime Changed)
{
    public Words For => Audience switch
    {
        "specialists" => new("For specialists", "للأخصائيين"), "admins" => new("For admins", "للإدارة"),
        "all" or "" => new("For everyone", "للجميع"), _ => new("For parents", "للأهل")
    };
}

public record UrgentRule(int Id, string Title, string[] Words, string Response, string Action, bool On)
{
    public (Words Text, string Tone) Level => Action switch
    {
        "emergency" => (new("Emergency", "طوارئ"), "off"), "urgent_support" => (new("Urgent help", "مساعدة عاجلة"), "wait"),
        _ => (new("Suggest a specialist", "اقتراح أخصائي"), "ok")
    };
}

/// <summary>What Rafiq did with a sentence that was tried on the Assistant rules page.</summary>
/// <param name="By">Who answered: "safety" (the built-in emergency words), "rule", "rafiq", or "none" when no model could be reached.</param>
/// <param name="Rule">The name of the administrator's rule that answered.</param>
/// <param name="Meant">The rule was found by its meaning, not by its words.</param>
/// <param name="Read">False when only the words of the rules could be compared, because the model was busy.</param>
/// <param name="Topics">The names of the team's topics that Rafiq used; null when it did not say.</param>
public record Trial(string Sentence, string By, string? Answer, string? Rule, bool Meant, bool Read, List<string>? Topics)
{
    public bool Stopped => By is "safety" or "rule";
}

/// <summary>The Assistant rules page. View: topics or rules. Edit: a number, "new", or empty.</summary>
public record AssistantModel(string View, string? Edit, List<Topic> Topics, List<UrgentRule> Rules, Topic? Topic, UrgentRule? Rule, int ParentLetters, Trial? Trial)
{
    public const int ReadLetters = 4000;
}

/// <summary>
/// The administrator's work on the platform itself: what the assistant knows and what it answers first,
/// the colours of the site and its contact address.
///  - AiKnowledgeEntries goes into the instructions of the assistants, AiSafetyRules answers before any model (AiAssistantService).
/// </summary>
public class AdminContentService(ApplicationDbContext db)
{
    public const string ContactSetting = "contactEmail", DefaultContact = "support@rafiq.com";
    private const int MaxRows = 300;

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void Log(ApplicationUser admin, string action, string reason) =>
        db.AdminActions.Add(new AdminAction { ActionType = action, Reason = reason.Length > 500 ? reason[..500] : reason, UserId = admin.Id });

    // ================= the assistant =================

    /// <summary>The words of a rule: one on each line.</summary>
    public static string[] Terms(string? triggerText) =>
        (triggerText ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public async Task<AssistantModel> AssistantAsync(string? view, string? edit, string? say, AiAssistantService assistant, CancellationToken cancel = default)
    {
        view = view == "rules" ? "rules" : "topics";
        var topics = (await db.AiKnowledgeEntries.AsNoTracking().OrderBy(k => k.EntryId).ToListAsync())
            .Select(k => new Topic(k.EntryId, k.Title, k.Content, k.Audience, k.IsActive, k.UpdatedAt)).ToList();
        var rules = (await db.AiSafetyRules.AsNoTracking().OrderBy(r => r.RuleId).ToListAsync())
            .Select(r => new UrgentRule(r.RuleId, r.Title ?? Terms(r.TriggerText).FirstOrDefault() ?? "", Terms(r.TriggerText), r.Response, r.Action ?? "professional", r.IsActive)).ToList();
        var topic = view == "topics" ? topics.FirstOrDefault(t => t.Id.ToString() == edit) : null;
        var rule = view == "rules" ? rules.FirstOrDefault(r => r.Id.ToString() == edit) : null;
        if (topic == null && rule == null && edit != "new") edit = null;

        Trial? trial = null;
        if (edit == null && Clean(say) is { } sentence)
        {
            sentence = sentence.Length > 300 ? sentence[..300] : sentence;
            var (hit, read, answer, used) = await assistant.TryAsync(sentence, cancel);
            trial = new(sentence, hit != null ? hit.RuleId == null ? "safety" : "rule" : answer != null ? "rafiq" : "none", hit?.Text ?? answer,
                rules.FirstOrDefault(r => r.Id == hit?.RuleId)?.Title, hit?.Meant == true, read, used == null ? null : topics.Where(t => used.Contains(t.Id)).Select(t => t.Title).ToList());
        }
        return new(view, edit, topics, rules, topic, rule, topics.Where(t => t.On && t.Audience is "" or "all" or "parent" or "parents").Sum(t => t.Title.Length + t.Content.Length + 5), trial);
    }

    public async Task<Result> SaveTopicAsync(ApplicationUser admin, int? id, string? title, string? content, string? audience, bool on)
    {
        (title, content) = (Clean(title), Clean(content?.Replace("\r\n", "\n")));
        if (title is not { Length: <= 120 }) return Result.Bad("Give the topic a title (up to 120 letters).", "اكتب عنوانًا للموضوع (حتى 120 حرفًا).");
        if (content is not { Length: >= 10 and <= 1500 }) return Result.Bad("Write what Rafiq should say (10 to 1500 letters).", "اكتب ما يقوله رفيق (من 10 إلى 1500 حرف).");
        if (audience is not ("parents" or "specialists" or "admins" or "all")) audience = "parents";
        var row = id == null ? null : await db.AiKnowledgeEntries.FindAsync(id.Value);
        if (id != null && row == null) return Result.Missing("This topic no longer exists.", "هذا الموضوع لم يعد موجودًا.");
        if (row == null)
        {
            if (await db.AiKnowledgeEntries.CountAsync() >= MaxRows) return Result.Bad("There are too many topics. Delete some first.", "المواضيع كثيرة. احذف بعضها أولًا.");
            db.AiKnowledgeEntries.Add(row = new AiKnowledgeEntry { ClientId = "knowledge_" + Guid.NewGuid().ToString("N") });
        }
        (row.Title, row.Content, row.Audience, row.IsActive, row.UpdatedAt, row.UserId) = (title, content, audience, on, DateTime.UtcNow, admin.Id);
        Log(admin, "ai-knowledge-updated", title);
        await db.SaveChangesAsync();
        return on ? Result.Done("Saved. Rafiq uses it from the next question.", "حُفظ. يستخدمه رفيق من السؤال القادم.")
            : Result.Done("Saved, and turned off. Rafiq does not use it.", "حُفظ وهو متوقف. لا يستخدمه رفيق.");
    }

    public async Task<Result> SaveRuleAsync(ApplicationUser admin, int? id, string? title, string? words, string? response, string? action, bool on)
    {
        (title, response) = (Clean(title), Clean(response?.Replace("\r\n", "\n")));
        var terms = (words ?? "").Split(['\n', '\r', ',', '،'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (title is not { Length: <= 120 }) return Result.Bad("Give the rule a name (up to 120 letters).", "اكتب اسمًا للقاعدة (حتى 120 حرفًا).");
        if (terms.Count is 0 or > 30 || terms.Any(t => t.Length is < 3 or > 60)) return Result.Bad("Write 1 to 30 words or phrases, each 3 to 60 letters.", "اكتب من كلمة إلى 30 كلمة أو عبارة، كل منها من 3 إلى 60 حرفًا.");
        if (response is not { Length: >= 10 and <= 1000 }) return Result.Bad("Write the answer families get (10 to 1000 letters).", "اكتب الرد الذي يصل للعائلة (من 10 إلى 1000 حرف).");
        if (action is not ("emergency" or "urgent_support" or "professional")) action = "professional";
        var row = id == null ? null : await db.AiSafetyRules.FindAsync(id.Value);
        if (id != null && row == null) return Result.Missing("This rule no longer exists.", "هذه القاعدة لم تعد موجودة.");
        if (row == null)
        {
            if (await db.AiSafetyRules.CountAsync() >= MaxRows) return Result.Bad("There are too many rules. Delete some first.", "القواعد كثيرة. احذف بعضها أولًا.");
            db.AiSafetyRules.Add(row = new AiSafetyRule { ClientId = "safety_" + Guid.NewGuid().ToString("N") });
        }
        (row.Title, row.TriggerText, row.Response, row.Action, row.IsActive) = (title, string.Join("\n", terms), response, action, on);
        row.Severity = action == "professional" ? "warning" : "critical";
        (row.UpdatedAt, row.UserId) = (DateTime.UtcNow, admin.Id);
        Log(admin, "ai-safety-updated", title);
        await db.SaveChangesAsync();
        return on ? Result.Done("Saved. The rule works from the next question.", "حُفظت. تعمل القاعدة من السؤال القادم.")
            : Result.Done("Saved, and turned off.", "حُفظت وهي متوقفة.");
    }

    /// <summary>Turns a topic on or off without opening it.</summary>
    public async Task<Result> SetTopicAsync(ApplicationUser admin, int id, bool on)
    {
        if (await db.AiKnowledgeEntries.FindAsync(id) is not { } row) return Result.Missing("This topic no longer exists.", "هذا الموضوع لم يعد موجودًا.");
        if (row.IsActive != on)
        {
            (row.IsActive, row.UpdatedAt, row.UserId) = (on, DateTime.UtcNow, admin.Id);
            Log(admin, "ai-knowledge-updated", (on ? "on: " : "off: ") + row.Title);
            await db.SaveChangesAsync();
        }
        return on ? Result.Done($"Rafiq uses “{row.Title}” from the next question.", $"يستخدم رفيق «{row.Title}» من السؤال القادم.") : Result.Done($"“{row.Title}” is off. Rafiq does not use it.", $"أُوقف «{row.Title}». لا يستخدمه رفيق.");
    }

    public async Task<Result> SetRuleAsync(ApplicationUser admin, int id, bool on)
    {
        if (await db.AiSafetyRules.FindAsync(id) is not { } row) return Result.Missing("This rule no longer exists.", "هذه القاعدة لم تعد موجودة.");
        var name = row.Title ?? Terms(row.TriggerText).FirstOrDefault() ?? "";
        if (row.IsActive != on)
        {
            (row.IsActive, row.UpdatedAt, row.UserId) = (on, DateTime.UtcNow, admin.Id);
            Log(admin, "ai-safety-updated", (on ? "on: " : "off: ") + name);
            await db.SaveChangesAsync();
        }
        return on ? Result.Done($"“{name}” works from the next question.", $"تعمل «{name}» من السؤال القادم.") : Result.Done($"“{name}” is off. It does not answer families.", $"أُوقفت «{name}». لا تجيب العائلات.");
    }

    public async Task<Result> DeleteTopicAsync(ApplicationUser admin, int id)
    {
        if (await db.AiKnowledgeEntries.FindAsync(id) is not { } row) return Result.Missing("This topic no longer exists.", "هذا الموضوع لم يعد موجودًا.");
        db.AiKnowledgeEntries.Remove(row);
        Log(admin, "ai-knowledge-updated", "deleted: " + row.Title);
        await db.SaveChangesAsync();
        return Result.Done("The topic is deleted.", "حُذف الموضوع.");
    }

    public async Task<Result> DeleteRuleAsync(ApplicationUser admin, int id)
    {
        if (await db.AiSafetyRules.FindAsync(id) is not { } row) return Result.Missing("This rule no longer exists.", "هذه القاعدة لم تعد موجودة.");
        db.AiSafetyRules.Remove(row);
        Log(admin, "ai-safety-updated", "deleted: " + row.Title);
        await db.SaveChangesAsync();
        return Result.Done("The rule is deleted.", "حُذفت القاعدة.");
    }

    // ================= the site =================

    private async Task SetAsync(ApplicationUser admin, string key, string value)
    {
        var setting = await db.AppSettings.FindAsync(key);
        if (setting == null) db.AppSettings.Add(setting = new AppSetting { SettingKey = key });
        if (setting.Value == value) return;
        (setting.Value, setting.UpdatedAt, setting.UpdatedByUserId) = (value, DateTime.UtcNow, admin.Id);
        Log(admin, "site-changed", key + ": " + value);
        await db.SaveChangesAsync();
    }

    public async Task<Result> SetColoursAsync(ApplicationUser admin, string? key)
    {
        if (SiteColours.Find(key) is not { } colour) return Result.Bad("Choose one of the colours.", "اختر أحد الألوان.");
        await SetAsync(admin, SiteColours.Setting, colour.Key);
        SiteColours.Use(colour);
        return Result.Done($"The site is in {colour.Name.English} now, for everyone.", $"صار الموقع بلون «{colour.Name.Arabic}» للجميع.");
    }

    /// <summary>The address in the footer of the public pages.</summary>
    public async Task<string> ContactAsync() =>
        (await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.SettingKey == ContactSetting))?.Value ?? DefaultContact;

    public async Task<Result> SetContactAsync(ApplicationUser admin, string? email)
    {
        email = Clean(email);
        if (email is not { Length: <= 100 } || !MailAddress.TryCreate(email, out var address) || address.Address != email || !address.Host.Contains('.'))
            return Result.Bad("Enter an email address, for example help@rafiq.com.", "أدخل بريدًا إلكترونيًا، مثل help@rafiq.com.");
        await SetAsync(admin, ContactSetting, email);
        return Result.Done("Saved. The new address is in the footer of the public pages.", "حُفظ. العنوان الجديد ظاهر أسفل الصفحات العامة.");
    }
}
