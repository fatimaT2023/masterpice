using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>How a specialist wants their profile to look. Saved as one document in Specialist.LookJson.</summary>
public class ProfileLook
{
    public string Colour { get; set; } = "family";
    public string Cover { get; set; } = "circles";
    public string Shape { get; set; } = "circle";
    public string Place { get; set; } = "side";
    public string Posts { get; set; } = "full";
    public string Tiles { get; set; } = "mix";
    public string First { get; set; } = "posts";
    /// <summary>A short line under the name.</summary>
    public string? Welcome { get; set; }
    /// <summary>The post that always comes first.</summary>
    public string? Pinned { get; set; }
    /// <summary>The name of the cover picture's file.</summary>
    public string? CoverFile { get; set; }
}

public class LookInput : ProfileLook
{
    public IFormFile? Picture { get; set; }
    public bool RemovePicture { get; set; }
}

public record LookChoice(string Key, Words Name, string? Swatch = null);
/// <param name="Name">The property of <see cref="ProfileLook"/> it sets, and the data- attribute of the profile that the styles read.</param>
public record LookOption(string Name, Words Title, LookChoice[] Choices);

public record LookModel(ProfileLook Form, PublicProfileModel Preview);

/// <summary>The colours and the baby on the cover of a post. The colours are written on the tile itself.</summary>
public record PostColour(string Key, Words Name, string Back, string Ink, string Round);

public class SpecialistLookService(ApplicationDbContext db, SpecialistPostService posts, IWebHostEnvironment env)
{
    public static readonly LookOption[] Options =
    [
        new("Colour", new("Colour", "اللون"),
        [
            new("family", new("Follows the child", "حسب الطفل"), "linear-gradient(120deg,#1f6f9f 50%,#a0486f 50%)"),
            new("blue", new("Blue", "أزرق"), "#1f6f9f"), new("green", new("Green", "أخضر"), "#0b6a58"), new("plum", new("Plum", "خوخي"), "#8e4a7d"),
            new("coral", new("Coral", "مرجاني"), "#b34a2c"), new("navy", new("Navy", "كحلي"), "#2c4170"), new("gold", new("Gold", "ذهبي"), "#855c0c")
        ]),
        new("Cover", new("Cover", "الغلاف"),
            [new("circles", new("Circles", "دوائر")), new("waves", new("Waves", "أمواج")), new("dots", new("Dots", "نقاط")), new("plain", new("Plain", "سادة")), new("photo", new("My picture", "صورتي"))]),
        new("Shape", new("Shape of your photo", "إطار صورتك"), [new("circle", new("Circle", "دائرة")), new("soft", new("Soft square", "مربع ناعم")), new("arch", new("Arch", "قوس"))]),
        new("Place", new("Your card", "مكان بطاقتك"), [new("side", new("At the side", "على الجانب")), new("top", new("On top", "في الأعلى"))]),
        new("Posts", new("Order of the posts", "ترتيب المنشورات"),
            [new("full", new("Full, with comments", "كاملة مع التعليقات")), new("mosaic", new("First one large", "الأول كبير")), new("grid", new("Equal squares", "مربعات متساوية")), new("feed", new("Cards with text", "بطاقات مع النص"))]),
        new("Tiles", new("Colours of the posts", "ألوان المنشورات"), [new("mix", new("Many colours", "ملونة")), new("one", new("My colour only", "لوني فقط"))]),
        new("First", new("What opens first", "ما يُفتح أولًا"), [new("posts", new("Posts", "المنشورات")), new("about", new("About me", "نبذة عني")), new("papers", new("Certificates", "الشهادات")), new("reviews", new("Reviews", "آراء الأهل"))])
    ];

    public static readonly PostColour[] Colours =
    [
        new("blue", new("Blue", "أزرق"), "#1f6f9f", "#ffffff", "#5aa9d6"), new("peach", new("Peach", "دراقي"), "#ff9f84", "#4d1a0a", "#ffc3b0"),
        new("butter", new("Butter", "أصفر"), "#ffd98f", "#4f3204", "#ffe9bd"), new("plum", new("Plum", "خوخي"), "#8e4a7d", "#ffffff", "#c58ab5"),
        new("mint", new("Mint", "نعناعي"), "#c9e3dc", "#123f38", "#e4f3ee"), new("green", new("Green", "أخضر"), "#0f5c4d", "#ffffff", "#3b8a7e")
    ];
    public static readonly (string Key, Words Name)[] Figures =
    [
        ("wave", new("Waving", "يلوّح")), ("peek", new("Peeking", "يختلس النظر")), ("look", new("Looking", "ينظر")), ("girl", new("Girl", "بنت")),
        ("smile", new("Laughing", "يضحك")), ("crawl", new("Crawling", "يحبو")), ("hide", new("Hiding", "يختبئ")), ("none", new("No picture", "بلا صورة"))
    ];

    /// <summary>The colour and the baby of a post. What the specialist left open changes from one post to the next.</summary>
    public static (PostColour Colour, string? Figure) CoverOf(SpecialistPost p)
    {
        var colour = Colours.FirstOrDefault(c => c.Key == p.Colour) ?? Colours[p.PostId % Colours.Length];
        var figure = Figures.Any(f => f.Key == p.Figure) ? p.Figure : Figures[p.PostId % 6].Key;
        return (colour, figure == "none" ? null : figure);
    }

    public static ProfileLook Read(Specialist s)
    {
        if (string.IsNullOrEmpty(s.LookJson)) return new();
        try { return JsonSerializer.Deserialize<ProfileLook>(s.LookJson) ?? new(); }
        catch (JsonException) { return new(); }
    }

    private static string? Value(ProfileLook look, string name) => typeof(ProfileLook).GetProperty(name)?.GetValue(look) as string;
    public static bool Chosen(ProfileLook look, LookOption option, LookChoice choice) => Value(look, option.Name) == choice.Key;

    public async Task<LookModel> PageAsync(Specialist me, LookInput? form = null)
    {
        var saved = Read(me);
        if (form == null) return new(saved, await posts.BuildAsync(me, saved, me.User));
        form.CoverFile = saved.CoverFile;
        return new(form, await posts.BuildAsync(me, Known(form), me.User));
    }

    // Only the choices on the page are kept; anything else becomes the usual look.
    private static ProfileLook Known(ProfileLook form)
    {
        var look = new ProfileLook { Welcome = form.Welcome, Pinned = form.Pinned, CoverFile = form.CoverFile };
        foreach (var o in Options)
            if (Value(form, o.Name) is { } value && o.Choices.Any(c => c.Key == value)) typeof(ProfileLook).GetProperty(o.Name)!.SetValue(look, value);
        return look;
    }

    public async Task<SpecialistPracticeService.Result> SaveAsync(Specialist me, LookInput form)
    {
        static SpecialistPracticeService.Result Bad(string english, string arabic) => SpecialistPracticeService.Result.Bad(english, arabic);
        var saved = Read(me);
        var look = Known(form);
        look.Welcome = string.IsNullOrWhiteSpace(form.Welcome) ? null : string.Join(' ', form.Welcome.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (look.Welcome?.Length > 90) return Bad("Keep your line under 90 characters.", "اجعل عبارتك أقل من 90 حرفًا.");
        look.Pinned = form.Pinned != null && db.SpecialistPosts.Any(p => p.ClientId == form.Pinned && p.SpecialistId == me.SpecialistId) ? form.Pinned : null;
        look.CoverFile = form.RemovePicture ? null : saved.CoverFile;
        if (form.Picture is { Length: > 0 } file)
        {
            var (name, problem) = await posts.StorePictureAsync(me.SpecialistId, file);
            if (problem != null) return problem;
            look.CoverFile = name;
            look.Cover = "photo";
        }
        if (look.Cover == "photo" && look.CoverFile == null)
        {
            if (!form.RemovePicture) return Bad("Choose a picture for the cover, or another kind of cover.", "اختر صورة للغلاف، أو نوعًا آخر من الأغلفة.");
            look.Cover = "circles";
        }
        me.LookJson = JsonSerializer.Serialize(look);
        me.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        if (saved.CoverFile != look.CoverFile) posts.DropPicture(me.SpecialistId, saved.CoverFile);
        return new(true, "Saved. Families see your new profile now.", "حُفظ. ترى العائلات ملفك الآن بشكله الجديد.");
    }

    /// <summary>The administrator takes a cover picture off a profile.</summary>
    public async Task<SpecialistPracticeService.Result> RemoveCoverAsync(ApplicationUser admin, string? id)
    {
        if (await db.Specialists.FirstOrDefaultAsync(x => x.ClientId == id) is not { } s) return SpecialistPracticeService.Result.Bad("This specialist was not found.", "لم نجد هذا الأخصائي.");
        var look = Read(s);
        if (look.CoverFile is not { } file) return SpecialistPracticeService.Result.Bad("This profile has no cover picture.", "لا توجد صورة غلاف في هذا الملف.");
        (look.CoverFile, look.Cover) = (null, "circles");
        s.LookJson = JsonSerializer.Serialize(look);
        db.AdminActions.Add(new AdminAction { ActionType = "cover-removed", UserId = admin.Id, SpecialistId = s.SpecialistId, TargetUserId = s.UserId });
        await db.SaveChangesAsync();
        posts.DropPicture(s.SpecialistId, file);
        return new(true, "The cover picture is removed.", "أُزيلت صورة الغلاف.");
    }

    public string? CoverPath(Specialist s) => posts.PicturePath(s.SpecialistId, Read(s).CoverFile);
}
