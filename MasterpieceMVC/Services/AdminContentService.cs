using System.Net.Mail;
using System.Text.Json;
using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Result = MasterpieceMVC.Services.AdminPeopleService.Result;

namespace MasterpieceMVC.Services;

/// <param name="Changed">The words are not the original ones any more.</param>
public record SkillRow(string Key, int Months, string Area, string English, string Arabic, bool Changed);
public record PlayRow(string Key, Words Title, int From, int Before, bool Paused, int Saved);
public record VaccineRow(Words Name, int Months, int Recorded);

/// <summary>The Content page. View: skills, play or vaccines.</summary>
/// <param name="Age">The open age: months for skills, the first month of the group for play ideas.</param>
public record ContentModel(string View, string? Search, int Age, int[] Ages, int SkillCount, int PlayCount, int PausedCount, int VaccineCount,
    List<SkillRow> Skills, List<PlayRow> Play, List<VaccineRow> Vaccines)
{
    public static readonly (string Key, Words Name)[] Areas =
    [
        ("social", new("Social and emotional", "اجتماعي وعاطفي")), ("language", new("Language and communication", "اللغة والتواصل")),
        ("cognitive", new("Learning and thinking", "التعلّم والتفكير")), ("movement", new("Movement and body", "الحركة والجسم"))
    ];

    /// <summary>"6 months", "2 years", "2½ years" / "6 أشهر"، "سنتان".</summary>
    public static Words AgeName(int months)
    {
        if (months == 0) return new("Birth", "الولادة");
        if (months == 30) return new("2½ years", "سنتان ونصف");
        if (months >= 12 && months % 12 == 0) return Words.Years(months / 12);
        return new(months + (months == 1 ? " month" : " months"), months switch { 1 => "شهر", 2 => "شهران", <= 10 => months + " أشهر", _ => months + " شهرًا" });
    }
}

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

/// <summary>What the assistant would do with a sentence that is tried on the page.</summary>
/// <param name="Rule">The administrator's rule that answers, or empty when a built-in word answers or none does.</param>
public record Trial(string Sentence, bool Stopped, string? Rule, string? Answer);

/// <summary>The Assistant rules page. View: topics or rules. Edit: a number, "new", or empty.</summary>
public record AssistantModel(string View, string? Edit, List<Topic> Topics, List<UrgentRule> Rules, Topic? Topic, UrgentRule? Rule, int ParentLetters, Trial? Trial)
{
    public const int ReadLetters = 4000;
}

/// <summary>
/// The administrator's work on the platform itself: the words and ideas families see, what the assistant knows and what it answers first,
/// the colours of the site and its contact address.
///  - Milestones, Activities, Vaccines: the library of the parents' pages.
///  - AiKnowledgeEntries goes into the instructions of the assistants, AiSafetyRules answers before any model (AiAssistantService).
/// </summary>
public class AdminContentService(ApplicationDbContext db, IWebHostEnvironment site)
{
    public const string ContactSetting = "contactEmail", DefaultContact = "support@rafiq.com";
    private const int MaxRows = 300;

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void Log(ApplicationUser admin, string action, string reason) =>
        db.AdminActions.Add(new AdminAction { ActionType = action, Reason = reason.Length > 500 ? reason[..500] : reason, UserId = admin.Id });

    // ================= what families see =================

    // Play ideas by age: under 1, 1 to 2, 2 to 4, 4 to 7 years.
    private static readonly int[] PlayAges = [0, 12, 24, 48];
    private static int PlayGroup(int from) => PlayAges.Last(a => a <= from);

    public async Task<ContentModel> LibraryAsync(string? view, int? age, string? search)
    {
        view = view is "play" or "vaccines" ? view : "skills";
        search = Clean(search);
        bool Fits(params string[] texts) => search == null || texts.Any(t => t.Contains(search, StringComparison.CurrentCultureIgnoreCase));

        var original = Originals();
        var skills = (await db.Milestones.AsNoTracking().OrderBy(m => m.AgeMonths).ThenBy(m => m.MilestoneId).ToListAsync())
            .Select(m => new SkillRow(m.MilestoneKey, m.AgeMonths, m.Area, m.TextEn, m.TextAr, original.TryGetValue(m.MilestoneKey, out var o) && (o.English != m.TextEn || o.Arabic != m.TextAr))).ToList();
        var play = (await db.Activities.AsNoTracking().OrderBy(a => a.MinAgeMonths).ThenBy(a => a.ActivityId).Select(a => new { a, Saved = a.ChildActivities.Count }).ToListAsync())
            .Select(x => new PlayRow(x.a.ActivityKey, new(x.a.TitleEn, x.a.TitleAr), x.a.MinAgeMonths, x.a.MaxAgeMonths, x.a.IsPaused, x.Saved)).ToList();
        var vaccines = (await db.Vaccines.AsNoTracking().OrderBy(v => v.DueAgeMonths).ThenBy(v => v.VaccineId).Select(v => new { v, Recorded = v.ChildVaccinations.Count(c => c.DeletedAt == null) }).ToListAsync())
            .Select(x => new VaccineRow(new(x.v.NameEn, x.v.NameAr), x.v.DueAgeMonths, x.Recorded)).ToList();

        var ages = view switch { "skills" => skills.Select(s => s.Months).Distinct().ToArray(), "play" => PlayAges, _ => [] };
        var open = age is { } a1 && ages.Contains(a1) ? a1 : ages.FirstOrDefault();
        return new(view, search, open, ages, skills.Count, play.Count, play.Count(p => p.Paused), vaccines.Count,
            view != "skills" ? [] : skills.Where(s => search == null ? s.Months == open : Fits(s.English, s.Arabic)).ToList(),
            view != "play" ? [] : play.Where(p => search == null ? PlayGroup(p.From) == open : Fits(p.Title.English, p.Title.Arabic)).ToList(),
            view != "vaccines" ? [] : vaccines.Where(v => Fits(v.Name.English, v.Name.Arabic)).ToList());
    }

    private static Dictionary<string, Words>? originals;

    /// <summary>The words the skills came with (Data/SeedData/milestones.json).</summary>
    private Dictionary<string, Words> Originals() => originals ??=
        (JsonNode.Parse(File.ReadAllText(Path.Combine(site.ContentRootPath, "Data", "SeedData", "milestones.json"))) as JsonArray ?? [])
        .ToDictionary(m => (string)m!["key"]!, m => new Words((string)m!["en"]!, (string)m["ar"]!));

    public async Task<Result> SaveSkillAsync(ApplicationUser admin, string? key, string? english, string? arabic, bool original)
    {
        if (await db.Milestones.FirstOrDefaultAsync(m => m.MilestoneKey == key) is not { } skill)
            return Result.Missing("This skill no longer exists.", "هذه المهارة لم تعد موجودة.");
        if (original && Originals().TryGetValue(skill.MilestoneKey, out var first)) (english, arabic) = (first.English, first.Arabic);
        (english, arabic) = (Clean(english), Clean(arabic));
        if (english is not { Length: >= 3 and <= 200 } || arabic is not { Length: >= 3 and <= 200 })
            return Result.Bad("Write the skill in both languages (3 to 200 letters).", "اكتب المهارة باللغتين (من 3 إلى 200 حرف).");
        if (skill.TextEn != english || skill.TextAr != arabic)
        {
            (skill.TextEn, skill.TextAr) = (english, arabic);
            Log(admin, "content-updated", "skill " + skill.MilestoneKey);
            await db.SaveChangesAsync();
        }
        return Result.Done("Saved. Families see these words in the growth journal now.", "حُفظت. تظهر هذه الكلمات للعائلات في سجل النمو الآن.");
    }

    public async Task<Result> SetPlayAsync(ApplicationUser admin, string? key, bool pause)
    {
        if (await db.Activities.FirstOrDefaultAsync(a => a.ActivityKey == key) is not { } idea)
            return Result.Missing("This idea no longer exists.", "هذه الفكرة لم تعد موجودة.");
        if (idea.IsPaused != pause)
        {
            idea.IsPaused = pause;
            Log(admin, "content-updated", (pause ? "paused " : "shown ") + idea.ActivityKey);
            await db.SaveChangesAsync();
        }
        return pause ? Result.Done($"“{idea.TitleEn}” is paused. Families are not offered it.", $"أُوقفت «{idea.TitleAr}». لن تُقترح على العائلات.")
            : Result.Done($"“{idea.TitleEn}” is offered to families again.", $"عادت «{idea.TitleAr}» إلى اقتراحات العائلات.");
    }

    /// <summary>The skills in the shape the growth journal reads: { "18": { "social": [ { en, ar } ] } }.</summary>
    public async Task<string> SkillsJsonAsync()
    {
        var rows = await db.Milestones.AsNoTracking().OrderBy(m => m.AgeMonths).ThenBy(m => m.MilestoneId).ToListAsync();
        return JsonSerializer.Serialize(rows.GroupBy(m => m.AgeMonths.ToString()).ToDictionary(g => g.Key,
            g => g.GroupBy(m => m.Area).ToDictionary(a => a.Key, a => a.OrderBy(m => m.MilestoneKey, StringComparer.Ordinal).Select(m => new { en = m.TextEn, ar = m.TextAr }))));
    }

    public async Task<string> PausedPlayJsonAsync() =>
        JsonSerializer.Serialize(await db.Activities.Where(a => a.IsPaused).Select(a => a.ActivityKey).ToListAsync());

    // ================= the assistant =================

    /// <summary>The words of a rule: one on each line.</summary>
    public static string[] Terms(string? triggerText) =>
        (triggerText ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public async Task<AssistantModel> AssistantAsync(string? view, string? edit, string? say, AiAssistantService assistant)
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
        if (view == "rules" && Clean(say) is { } sentence)
        {
            sentence = sentence.Length > 300 ? sentence[..300] : sentence;
            var hit = await assistant.TryAsync(sentence);
            trial = new(sentence, hit != null, hit?.RuleId is { } id ? rules.FirstOrDefault(r => r.Id == id)?.Title : null, hit?.Text);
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
