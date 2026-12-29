using System.Text.Json;
using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Result = MasterpieceMVC.Services.AdminPeopleService.Result;

namespace MasterpieceMVC.Services;

/// <param name="Own">Added by the team, not part of the original library.</param>
/// <param name="Changed">An original one whose words or age are not the original ones any more.</param>
public record SkillRow(string Key, int Months, string Area, Words Text, bool Off, bool Own, bool Changed);
public record PlayRow(string Key, Words Title, Words? How, string? Skill, int From, int Before, bool Off, bool Own, bool Changed, int Saved);
public record VaccineRow(string Key, Words Name, Words? Note, int Months, DateOnly? BornFrom, bool Off, bool Own, bool Changed, int Recorded);

/// <summary>The Content page: everything for one age. View: all, skills, play, vaccines or off (what is turned off, for every age).</summary>
/// <param name="Children">How many children on Rafiq are this age now.</param>
public record ContentModel(string View, string? Search, int Age, int Children, Dictionary<int, int> PerAge, int OffCount,
    List<SkillRow> Skills, List<PlayRow> Play, List<VaccineRow> Vaccines)
{
    /// <summary>The ages of the page, in months. A child belongs to the last one that is not above their age.</summary>
    public static readonly int[] Stops = [0, 2, 4, 6, 9, 12, 15, 18, 24, 30, 36, 48, 60, 72];
    /// <summary>The ages of the skills lists: the checkpoints of the CDC (wwwroot/parent/age-content.js).</summary>
    public static readonly int[] SkillAges = [2, 4, 6, 9, 12, 15, 18, 24, 30, 36, 48, 60];
    public const int LastPlayMonth = 84;

    public static int StopOf(int months) => Stops.Last(s => s <= Math.Max(0, months));
    public static int After(int stop) => Stops.Where(s => s > stop).DefaultIfEmpty(1000).First();

    public static readonly (string Key, Words Name)[] Areas =
    [
        ("social", new("Social and emotional", "اجتماعي وعاطفي")), ("language", new("Language and communication", "اللغة والتواصل")),
        ("cognitive", new("Learning and thinking", "التعلّم والتفكير")), ("movement", new("Movement and body", "الحركة والجسم"))
    ];

    /// <summary>What a play idea supports: the keys of wwwroot/parent/activity-matching.js.</summary>
    public static readonly (string Key, Words Name)[] Goals =
    [
        ("communication", new("Talking", "الحكي والتواصل")), ("social", new("Playing together", "اللعب مع الآخرين")), ("fine_motor", new("Using the hands", "حركة اليدين")),
        ("thinking", new("Thinking", "الانتباه والتفكير")), ("creativity", new("Imagination", "الخيال والقصص")), ("self_help", new("Daily tasks", "المهام اليومية"))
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

/// <summary>The form of one skill, play idea or vaccine. The names are the names of its fields.</summary>
public class ContentInput
{
    /// <summary>skill, play or vaccine.</summary>
    public string Kind { get; set; } = "skill";
    /// <summary>Empty for a new one.</summary>
    public string? Key { get; set; }
    public string? English { get; set; }
    public string? Arabic { get; set; }
    /// <summary>In months: the age of a skill or a vaccine, the first age of a play idea.</summary>
    public int? From { get; set; }
    /// <summary>In months: a play idea is not offered from this age on.</summary>
    public int? Before { get; set; }
    /// <summary>The area of a skill, or what a play idea supports.</summary>
    public string? Area { get; set; }
    /// <summary>The steps of a play idea (one on each line), or what a vaccine protects from.</summary>
    public string? MoreEnglish { get; set; }
    public string? MoreArabic { get; set; }
    public string? NeedsEnglish { get; set; }
    public string? NeedsArabic { get; set; }
    public DateOnly? BornFrom { get; set; }
    /// <summary>A vaccine is saved only after it was compared with the schedule of the Ministry of Health.</summary>
    public bool Checked { get; set; }
}

/// <param name="Used">Families have saved something with it, so it can be turned off but not deleted.</param>
public record ContentForm(ContentInput Input, bool Own, bool Changed, bool Off, int Used)
{
    public bool Fresh => string.IsNullOrEmpty(Input.Key);
}

/// <summary>
/// The library families see: skills (Milestones), play ideas (Activities) and vaccines. The administrator adds, changes, turns off and deletes them
/// (Content page). The original ones (Data/SeedData) can be turned off or brought back to their first words, never deleted: the seeder would add them again.
///  - Skills: Views/Parent/Milestones.cshtml writes them for the growth journal.
///  - Play ideas and vaccines: ParentPageData sends them to daily-moments.js and jordan-vaccines.js.
/// </summary>
public class ContentLibraryService(ApplicationDbContext db, IWebHostEnvironment site)
{
    private const string OwnKey = "own-";
    private const int MaxOwn = 300;

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static bool IsOwn(string key) => key.StartsWith(OwnKey);
    private static Words? Pair(string? en, string? ar) => string.IsNullOrEmpty(en) && string.IsNullOrEmpty(ar) ? null : new(en ?? "", ar ?? "");
    private void Log(ApplicationUser admin, string what) =>
        db.AdminActions.Add(new AdminAction { ActionType = "content-updated", Reason = what.Length > 500 ? what[..500] : what, UserId = admin.Id });

    // ================= the original library =================

    private static Dictionary<string, ContentInput>? originals;

    private Dictionary<string, ContentInput> Originals()
    {
        if (originals != null) return originals;
        JsonNode?[] Read(string file) => (JsonNode.Parse(File.ReadAllText(Path.Combine(site.ContentRootPath, "Data", "SeedData", file))) as JsonArray ?? []).ToArray();
        var all = new Dictionary<string, ContentInput>();
        foreach (var m in Read("milestones.json"))
            all["skill" + (string)m!["key"]!] = new() { Kind = "skill", Key = (string)m["key"]!, English = (string)m["en"]!, Arabic = (string)m["ar"]!, From = (int)m["age"]!, Area = (string)m["area"]! };
        foreach (var a in Read("activities.json"))
            all["play" + (string)a!["key"]!] = new() { Kind = "play", Key = (string)a["key"]!, English = (string)a["en"]!, Arabic = (string)a["ar"]!, From = (int)a["min"]!, Before = (int)a["max"]!,
                Area = (string)a["skill"]!, MoreEnglish = (string)a["howEn"]!, MoreArabic = (string)a["howAr"]! };
        foreach (var v in Read("vaccines.json"))
            all["vaccine" + (string)v!["key"]!] = new() { Kind = "vaccine", Key = (string)v["key"]!, English = (string)v["en"]!, Arabic = (string)v["ar"]!, From = (int)v["months"]!,
                MoreEnglish = (string?)v["noteEn"], MoreArabic = (string?)v["noteAr"], BornFrom = (string?)v["from"] is { } day ? DateOnly.Parse(day) : null };
        return originals = all;
    }

    private bool Differs(ContentInput now) => Originals().TryGetValue(now.Kind + now.Key, out var o) &&
        ((now.English, now.Arabic, now.From, now.Before, now.Area, now.BornFrom) != (o.English, o.Arabic, o.From, o.Before, o.Area, o.BornFrom)
         || (now.MoreEnglish ?? "") != (o.MoreEnglish ?? "") || (now.MoreArabic ?? "") != (o.MoreArabic ?? "") || !string.IsNullOrEmpty(now.NeedsEnglish + now.NeedsArabic));

    private static ContentInput Form(Milestone m) => new() { Kind = "skill", Key = m.MilestoneKey, English = m.TextEn, Arabic = m.TextAr, From = m.AgeMonths, Area = m.Area };
    private static ContentInput Form(Activity a) => new() { Kind = "play", Key = a.ActivityKey, English = a.TitleEn, Arabic = a.TitleAr, From = a.MinAgeMonths, Before = a.MaxAgeMonths,
        Area = a.Skill, MoreEnglish = a.HowEn, MoreArabic = a.HowAr, NeedsEnglish = a.NeedsEn, NeedsArabic = a.NeedsAr };
    private static ContentInput Form(Vaccine v) => new() { Kind = "vaccine", Key = v.ScheduleKey, English = v.NameEn, Arabic = v.NameAr, From = v.DueAgeMonths,
        MoreEnglish = v.NoteEn, MoreArabic = v.NoteAr, BornFrom = v.BornFrom };

    // ================= the page =================

    public async Task<ContentModel> LibraryAsync(string? view, int? age, string? search)
    {
        view = view is "skills" or "play" or "vaccines" or "off" ? view : "all";
        search = Clean(search);
        if (search != null) view = "all";
        bool Fits(params string?[] texts) => texts.Any(t => t?.Contains(search!, StringComparison.CurrentCultureIgnoreCase) == true);

        var skills = (await db.Milestones.AsNoTracking().OrderBy(m => m.AgeMonths).ThenBy(m => m.MilestoneId).ToListAsync())
            .Select(m => new SkillRow(m.MilestoneKey, m.AgeMonths, m.Area, new(m.TextEn, m.TextAr), m.IsHidden, IsOwn(m.MilestoneKey), Differs(Form(m)))).ToList();
        var play = (await db.Activities.AsNoTracking().Select(a => new { a, Saved = a.ChildActivities.Count }).ToListAsync())
            .OrderBy(x => x.a.MinAgeMonths).ThenBy(x => x.a.MaxAgeMonths).ThenBy(x => x.a.ActivityId)
            .Select(x => new PlayRow(x.a.ActivityKey, new(x.a.TitleEn, x.a.TitleAr), Pair(x.a.HowEn, x.a.HowAr), x.a.Skill, x.a.MinAgeMonths, x.a.MaxAgeMonths, x.a.IsPaused,
                IsOwn(x.a.ActivityKey), Differs(Form(x.a)), x.Saved)).ToList();
        var vaccines = (await db.Vaccines.AsNoTracking().OrderBy(v => v.DueAgeMonths).ThenBy(v => v.VaccineId).Select(v => new { v, Recorded = v.ChildVaccinations.Count(c => c.DeletedAt == null) }).ToListAsync())
            .Select(x => new VaccineRow(x.v.ScheduleKey, new(x.v.NameEn, x.v.NameAr), Pair(x.v.NoteEn, x.v.NoteAr), x.v.DueAgeMonths, x.v.BornFrom, x.v.IsHidden,
                IsOwn(x.v.ScheduleKey), Differs(Form(x.v)), x.Recorded)).ToList();

        var births = await db.Children.Where(c => c.ArchivedAt == null).Select(c => c.DateOfBirth).ToListAsync();
        var today = DateOnly.FromDateTime(AiAssistantService.JordanNow());
        var ages = births.Select(b => (today.Year - b.Year) * 12 + today.Month - b.Month - (today.Day < b.Day ? 1 : 0)).Where(m => m is >= 0 and < ContentModel.LastPlayMonth)
            .GroupBy(ContentModel.StopOf).ToDictionary(g => g.Key, g => g.Count());
        // The page opens at the age most children have now.
        var open = age is { } a1 ? ContentModel.StopOf(a1) : ages.Count > 0 ? ages.OrderByDescending(x => x.Value).ThenBy(x => x.Key).First().Key : 24;

        bool PlaysAt(PlayRow p, int stop) => p.From < ContentModel.After(stop) && p.Before > stop;
        var perAge = ContentModel.Stops.ToDictionary(s => s, s =>
            skills.Count(x => !x.Off && x.Months == s) + play.Count(x => !x.Off && PlaysAt(x, s)) + vaccines.Count(x => !x.Off && ContentModel.StopOf(x.Months) == s));
        var off = skills.Count(x => x.Off) + play.Count(x => x.Off) + vaccines.Count(x => x.Off);

        if (search != null)
        {
            skills = skills.Where(s => Fits(s.Text.English, s.Text.Arabic)).ToList();
            play = play.Where(p => Fits(p.Title.English, p.Title.Arabic, p.How?.English, p.How?.Arabic)).ToList();
            vaccines = vaccines.Where(v => Fits(v.Name.English, v.Name.Arabic, v.Note?.English, v.Note?.Arabic)).ToList();
        }
        else if (view == "off")
            (skills, play, vaccines) = (skills.Where(x => x.Off).ToList(), play.Where(x => x.Off).ToList(), vaccines.Where(x => x.Off).ToList());
        else
            (skills, play, vaccines) = (skills.Where(s => s.Months == open).ToList(), play.Where(p => PlaysAt(p, open)).ToList(), vaccines.Where(v => ContentModel.StopOf(v.Months) == open).ToList());
        return new(view, search, open, ages.GetValueOrDefault(open), perAge, off, skills, play, vaccines);
    }

    /// <summary>The form of an existing one, or an empty one for this age. Null when it no longer exists.</summary>
    public async Task<ContentForm?> FormAsync(string? kind, string? key, int? age)
    {
        kind = kind is "play" or "vaccine" ? kind : "skill";
        if (string.IsNullOrEmpty(key))
        {
            var from = ContentModel.StopOf(age ?? 24);
            if (kind == "skill" && !ContentModel.SkillAges.Contains(from)) from = from == 0 ? 2 : 60;
            return new(new() { Kind = kind, From = from, Before = kind == "play" ? Math.Min(ContentModel.After(from), ContentModel.LastPlayMonth) : null }, true, false, false, 0);
        }
        if (kind == "skill" && await db.Milestones.AsNoTracking().Where(m => m.MilestoneKey == key).Select(m => new { m, Used = m.ChildMilestones.Count }).FirstOrDefaultAsync() is { } s)
            return new(Form(s.m), IsOwn(key), Differs(Form(s.m)), s.m.IsHidden, s.Used);
        if (kind == "play" && await db.Activities.AsNoTracking().Where(a => a.ActivityKey == key).Select(a => new { a, Used = a.ChildActivities.Count }).FirstOrDefaultAsync() is { } p)
            return new(Form(p.a), IsOwn(key), Differs(Form(p.a)), p.a.IsPaused, p.Used);
        if (kind == "vaccine" && await db.Vaccines.AsNoTracking().Where(v => v.ScheduleKey == key).Select(v => new { v, Used = v.ChildVaccinations.Count }).FirstOrDefaultAsync() is { } d)
            return new(Form(d.v), IsOwn(key), Differs(Form(d.v)), d.v.IsHidden, d.Used);
        return null;
    }

    // ================= changes =================

    private static readonly Result Gone = Result.Missing("This no longer exists.", "هذا العنصر لم يعد موجودًا.");
    private static string[] Lines(string? s) => (s ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public async Task<Result> SaveAsync(ApplicationUser admin, ContentInput x)
    {
        (x.English, x.Arabic, x.NeedsEnglish, x.NeedsArabic) = (Clean(x.English), Clean(x.Arabic), Clean(x.NeedsEnglish), Clean(x.NeedsArabic));
        (x.MoreEnglish, x.MoreArabic) = (string.Join("\n", Lines(x.MoreEnglish)), string.Join("\n", Lines(x.MoreArabic)));
        return x.Kind switch { "play" => await SavePlayAsync(admin, x), "vaccine" => await SaveVaccineAsync(admin, x), _ => await SaveSkillAsync(admin, x) };
    }

    /// <summary>Brings an original one back to its first words and age.</summary>
    public async Task<Result> RestoreAsync(ApplicationUser admin, string? kind, string? key)
    {
        if (!Originals().TryGetValue(kind + key, out var o)) return Gone;
        var result = await SaveAsync(admin, new() { Kind = o.Kind, Key = o.Key, English = o.English, Arabic = o.Arabic, From = o.From, Before = o.Before, Area = o.Area,
            MoreEnglish = o.MoreEnglish, MoreArabic = o.MoreArabic, BornFrom = o.BornFrom, Checked = true });
        return result.Ok ? Result.Done("The original is back.", "عاد النص الأصلي.") : result;
    }

    private static Result Saved(bool isNew, bool off, string whereEn, string whereAr) =>
        off ? Result.Done("Saved. It is turned off, so families do not see it.", "حُفظ. هو متوقف، فلا تراه العائلات.")
        : isNew ? Result.Done("Added. Families see it on the " + whereEn + " page now.", "أُضيف. تراه العائلات الآن في صفحة " + whereAr + ".")
        : Result.Done("Saved. Families see it on the " + whereEn + " page now.", "حُفظ. تراه العائلات الآن في صفحة " + whereAr + ".");
    private static readonly Result Full = Result.Bad("There are too many additions. Delete some first.", "الإضافات كثيرة. احذف بعضها أولًا.");
    private static string NewKey() => OwnKey + Guid.NewGuid().ToString("N")[..12];

    private async Task<Result> SaveSkillAsync(ApplicationUser admin, ContentInput x)
    {
        if (x.English is not { Length: >= 3 and <= 200 } || x.Arabic is not { Length: >= 3 and <= 200 })
            return Result.Bad("Write the skill in both languages (3 to 200 letters).", "اكتب المهارة باللغتين (من 3 إلى 200 حرف).");
        if (x.From is not { } age || !ContentModel.SkillAges.Contains(age)) return Result.Bad("Choose the age.", "اختر العمر.");
        if (ContentModel.Areas.All(a => a.Key != x.Area)) return Result.Bad("Choose what the skill is about.", "اختر مجال المهارة.");
        var row = x.Key == null ? null : await db.Milestones.FirstOrDefaultAsync(m => m.MilestoneKey == x.Key);
        if (x.Key != null && row == null) return Gone;
        var isNew = row == null;
        if (row == null)
        {
            if (await db.Milestones.CountAsync(m => m.MilestoneKey.StartsWith(OwnKey)) >= MaxOwn) return Full;
            db.Milestones.Add(row = new Milestone { MilestoneKey = NewKey() });
        }
        // The age and the area of an original skill are the CDC's: only its words change.
        if (IsOwn(row.MilestoneKey)) (row.AgeMonths, row.Area) = (age, x.Area!);
        (row.TextEn, row.TextAr) = (x.English, x.Arabic);
        return await StoreAsync(admin, isNew, "skill: " + x.English, row.IsHidden, "growth journal", "سجل النمو");
    }

    private async Task<Result> SavePlayAsync(ApplicationUser admin, ContentInput x)
    {
        if (x.English is not { Length: >= 3 and <= 100 } || x.Arabic is not { Length: >= 3 and <= 100 })
            return Result.Bad("Write the name in both languages (3 to 100 letters).", "اكتب الاسم باللغتين (من 3 إلى 100 حرف).");
        if (x.From is not { } from || x.Before is not { } before || from < 0 || before > ContentModel.LastPlayMonth || from >= before)
            return Result.Bad("The last age must be after the first one.", "يجب أن يكون العمر الأخير بعد العمر الأول.");
        if (ContentModel.Goals.All(g => g.Key != x.Area)) return Result.Bad("Choose what the idea supports.", "اختر ما تدعمه الفكرة.");
        var (en, ar) = (Lines(x.MoreEnglish), Lines(x.MoreArabic));
        if (en.Length is 0 or > 6 || en.Length != ar.Length || x.MoreEnglish!.Length > 1000 || x.MoreArabic!.Length > 1000 || en.Concat(ar).Any(s => s.Length < 5))
            return Result.Bad("Write 1 to 6 steps, one on each line, and the same number in both languages.", "اكتب من خطوة إلى 6 خطوات، كل خطوة في سطر، وبالعدد نفسه في اللغتين.");
        if ((x.NeedsEnglish == null) != (x.NeedsArabic == null) || x.NeedsEnglish?.Length > 150 || x.NeedsArabic?.Length > 150)
            return Result.Bad("Write what is needed in both languages, or leave both empty.", "اكتب ما يلزم باللغتين، أو اترك الاثنين فارغين.");
        var row = x.Key == null ? null : await db.Activities.FirstOrDefaultAsync(a => a.ActivityKey == x.Key);
        if (x.Key != null && row == null) return Gone;
        var isNew = row == null;
        if (row == null)
        {
            if (await db.Activities.CountAsync(a => a.ActivityKey.StartsWith(OwnKey)) >= MaxOwn) return Full;
            db.Activities.Add(row = new Activity { ActivityKey = NewKey() });
        }
        (row.TitleEn, row.TitleAr, row.MinAgeMonths, row.MaxAgeMonths, row.Skill) = (x.English, x.Arabic, from, before, x.Area);
        (row.HowEn, row.HowAr, row.NeedsEn, row.NeedsAr) = (x.MoreEnglish, x.MoreArabic, x.NeedsEnglish, x.NeedsArabic);
        return await StoreAsync(admin, isNew, "play: " + x.English, row.IsPaused, "play", "اللعب");
    }

    private async Task<Result> SaveVaccineAsync(ApplicationUser admin, ContentInput x)
    {
        if (x.English is not { Length: >= 3 and <= 100 } || x.Arabic is not { Length: >= 3 and <= 100 })
            return Result.Bad("Write the name in both languages (3 to 100 letters).", "اكتب الاسم باللغتين (من 3 إلى 100 حرف).");
        if (x.From is not (>= 0 and <= 216)) return Result.Bad("Write the age in months (0 to 216).", "اكتب العمر بالأشهر (من 0 إلى 216).");
        if (x.MoreEnglish!.Length > 200 || x.MoreArabic!.Length > 200 || (x.MoreEnglish == "") != (x.MoreArabic == ""))
            return Result.Bad("Write what it protects from in both languages (up to 200 letters), or leave both empty.", "اكتب ممّ يحمي باللغتين (حتى 200 حرف)، أو اترك الاثنين فارغين.");
        if (!x.Checked) return Result.Bad("Compare it with the schedule of the Ministry of Health first, then tick the box.", "قارنه أولًا بجدول وزارة الصحة، ثم ضع العلامة.");
        var row = x.Key == null ? null : await db.Vaccines.FirstOrDefaultAsync(v => v.ScheduleKey == x.Key);
        if (x.Key != null && row == null) return Gone;
        var isNew = row == null;
        if (row == null)
        {
            if (await db.Vaccines.CountAsync(v => v.ScheduleKey.StartsWith(OwnKey)) >= MaxOwn) return Full;
            db.Vaccines.Add(row = new Vaccine { ScheduleKey = NewKey(), DoseNumber = 1 });
        }
        (row.NameEn, row.NameAr, row.DueAgeMonths, row.NoteEn, row.NoteAr, row.BornFrom) = (x.English, x.Arabic, x.From.Value, x.MoreEnglish, x.MoreArabic, x.BornFrom);
        return await StoreAsync(admin, isNew, "vaccine: " + x.English, row.IsHidden, "health", "الصحة");
    }

    private async Task<Result> StoreAsync(ApplicationUser admin, bool isNew, string what, bool off, string whereEn, string whereAr)
    {
        if (db.ChangeTracker.HasChanges())
        {
            Log(admin, (isNew ? "added " : "changed ") + what);
            await db.SaveChangesAsync();
        }
        return Saved(isNew, off, whereEn, whereAr);
    }

    public async Task<Result> SetAsync(ApplicationUser admin, string? kind, string? key, bool on)
    {
        Words? name = null;
        if (kind == "skill" && await db.Milestones.FirstOrDefaultAsync(m => m.MilestoneKey == key) is { } skill) { skill.IsHidden = !on; name = new(skill.TextEn, skill.TextAr); }
        else if (kind == "play" && await db.Activities.FirstOrDefaultAsync(a => a.ActivityKey == key) is { } idea) { idea.IsPaused = !on; name = new(idea.TitleEn, idea.TitleAr); }
        else if (kind == "vaccine" && await db.Vaccines.FirstOrDefaultAsync(v => v.ScheduleKey == key) is { } dose) { dose.IsHidden = !on; name = new(dose.NameEn, dose.NameAr); }
        if (name == null) return Gone;
        if (db.ChangeTracker.HasChanges())
        {
            Log(admin, (on ? "on " : "off ") + kind + ": " + name.English);
            await db.SaveChangesAsync();
        }
        return on ? Result.Done($"Families see “{name.English}” again.", $"عادت العائلات ترى «{name.Arabic}».")
            : Result.Done($"“{name.English}” is off. What families saved with it stays.", $"أُوقف «{name.Arabic}». ما حفظته العائلات منه يبقى.");
    }

    public async Task<Result> DeleteAsync(ApplicationUser admin, string? kind, string? key)
    {
        if (await FormAsync(kind, key, null) is not { Fresh: false } form) return Gone;
        if (!form.Own) return Result.Bad("This is part of the original library. You can turn it off.", "هذا جزء من المكتبة الأصلية. يمكنك إيقافه.");
        if (form.Used > 0) return Result.Bad("Families have saved it with their children, so it stays. You can turn it off.", "حفظته عائلات مع أطفالها، لذلك يبقى. يمكنك إيقافه.");
        if (kind == "play") db.Activities.Remove(await db.Activities.FirstAsync(a => a.ActivityKey == key));
        else if (kind == "vaccine") db.Vaccines.Remove(await db.Vaccines.FirstAsync(v => v.ScheduleKey == key));
        else db.Milestones.Remove(await db.Milestones.FirstAsync(m => m.MilestoneKey == key));
        Log(admin, "deleted " + kind + ": " + form.Input.English);
        await db.SaveChangesAsync();
        return Result.Done("It is deleted.", "حُذف.");
    }

    // ================= for the parents' pages =================

    /// <summary>The skills in the shape the growth journal reads: { "18": { "social": [ { key, en, ar, own } ] } }.</summary>
    public async Task<string> SkillsJsonAsync()
    {
        var rows = await db.Milestones.AsNoTracking().Where(m => !m.IsHidden).OrderBy(m => m.AgeMonths).ThenBy(m => m.MilestoneId).ToListAsync();
        return JsonSerializer.Serialize(rows.GroupBy(m => m.AgeMonths.ToString()).ToDictionary(g => g.Key,
            g => g.GroupBy(m => m.Area).ToDictionary(a => a.Key, a => a.Select(m => new { key = m.MilestoneKey, en = m.TextEn, ar = m.TextAr, own = IsOwn(m.MilestoneKey) }))));
    }

    public async Task<string> PausedPlayJsonAsync() =>
        JsonSerializer.Serialize(await db.Activities.Where(a => a.IsPaused).Select(a => a.ActivityKey).ToListAsync());

    /// <summary>The play ideas that are not in daily-moments.js, or not as it has them.</summary>
    public async Task<string> PlayJsonAsync() =>
        JsonSerializer.Serialize((await db.Activities.AsNoTracking().OrderBy(a => a.ActivityId).ToListAsync()).Where(a => IsOwn(a.ActivityKey) || Differs(Form(a))).Select(a => new
        {
            id = a.ActivityKey, title = a.TitleEn, titleAr = a.TitleAr, minMonths = a.MinAgeMonths, maxMonthsExclusive = a.MaxAgeMonths, steps = Lines(a.HowEn), stepsAr = Lines(a.HowAr),
            materials = a.NeedsEn, materialsAr = a.NeedsAr, targetSkill = a.Skill
        }));

    public async Task<string> VaccinesJsonAsync() =>
        JsonSerializer.Serialize((await db.Vaccines.AsNoTracking().OrderBy(v => v.DueAgeMonths).ThenBy(v => v.VaccineId).ToListAsync()).Select(v => new
        {
            key = v.ScheduleKey, en = v.NameEn, ar = v.NameAr, months = v.DueAgeMonths, noteEn = v.NoteEn, noteAr = v.NoteAr, from = v.BornFrom?.ToString("yyyy-MM-dd"), off = v.IsHidden
        }));
}
