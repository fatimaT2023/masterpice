using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

public class PostInput
{
    public string? Id { get; set; }
    public string? Type { get; set; }
    public string? Title { get; set; }
    public string? Text { get; set; }
    public string? Video { get; set; }
    public IFormFile? Picture { get; set; }
    public bool RemovePicture { get; set; }
    public string? Colour { get; set; }
    public string? Figure { get; set; }
    /// <summary>"No child can be recognised in this post."</summary>
    public bool Safe { get; set; }
}

/// <summary>The writing box on the specialist's own profile.</summary>
/// <param name="Editing">The saved post that is open in the form, or null for a new one.</param>
public record MyPosts(PostInput Form, SpecialistPost? Editing, bool Open, string Name, string? Photo);

/// <summary>What another family wrote after a session.</summary>
/// <param name="Name">Only when they chose to show it.</param>
public record PublicReview(int Rating, string? Comment, string? Name, Words From, DateOnly On);

/// <summary>A session this parent can still review.</summary>
public record ReviewWaiting(string Booking, string Child, DateOnly On);

/// <summary>The profile families open. Everything here is public between members of the site.</summary>
/// <param name="Shown">What the specialist wrote for families on the "Public profile" page.</param>
public record PublicProfileModel(Specialist Who, string? Photo, List<SpecialistPost> Posts, List<PublicReview> Reviews, ProfileLook Look,
    List<(DateOnly Day, List<TimeOnly> Times)> Free, JsonObject? Shown, Dictionary<int, PostTalk> Talk, List<ReviewWaiting> Waiting)
{
    public PostCard Card(SpecialistPost p) => new(p, Who, Photo, Talk[p.PostId]) { Own = Mine != null };
    /// <summary>True on the specialist's own page: the same profile, only to look at.</summary>
    public bool Preview { get; init; }
    /// <summary>Set when the specialist opens their own profile: the writing box and the edit buttons appear.</summary>
    public MyPosts? Mine { get; init; }
    public string? Said(string key) => Shown?[key] is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim().Length > 0 ? s.Trim() : null;
    public IEnumerable<(string Title, string Url)> Certificates => (Shown?["certificates"] as JsonArray ?? []).OfType<JsonObject>()
        .Select(c => (c["title"]?.ToString() ?? "", c["url"]?.ToString() ?? "")).Where(c => c.Item1.Length > 0 && (SpecialistPracticeService.IsPublicLink(c.Item2) || IsCertificatePicture(c.Item2)));
    /// <summary>A certificate the specialist uploaded (the others are links).</summary>
    public static bool IsCertificatePicture(string? url) => url?.StartsWith("/files/certificate/", StringComparison.Ordinal) == true;
    /// <summary>The parts families read, and whether each one is written.</summary>
    public Dictionary<string, bool> Parts => new()
    {
        ["photo"] = Photo != null, ["bio"] = !string.IsNullOrWhiteSpace(Who.Bio), ["price"] = true, ["sessions"] = Said("ageGroups") != null && Said("duration") != null,
        ["approach"] = Said("approach") != null, ["first"] = Said("firstSession") != null, ["cancel"] = Said("cancellation") != null, ["papers"] = Certificates.Any()
    };
    public double Rating => Reviews.Count == 0 ? 0 : Math.Round(Reviews.Average(r => r.Rating), 1);
}

/// <summary>Posts of the specialists: written on their own page, read on their profile, and hidden by an administrator when needed.</summary>
public class SpecialistPostService(ApplicationDbContext db, BookingService bookings, PostTalkService talk, FamilyService families, IWebHostEnvironment env)
{
    public const int MaxPosts = 60, MaxText = 1000, MaxTitle = 90, MaxPicture = 4 * 1024 * 1024;

    /// <summary>The kinds of posts, with the drawing on their tile when there is no picture.</summary>
    public static readonly (string Key, Words Name, string Icon)[] Types =
    [
        ("tip", new("Tip", "نصيحة"), "M4 5h16v11H9l-5 4z"),
        ("activity", new("Activity", "نشاط"), "M12 6c-2-2-5-2-8-2v14c3 0 6 0 8 2 2-2 5-2 8-2V4c-3 0-6 0-8 2zM12 6v14"),
        ("question", new("Common question", "سؤال شائع"), "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM9.500 9.500a2.500 2.500 0 1 1 3.500 2.300c-.700.300-1 .800-1 1.700M12 16.500h.01"),
        ("video", new("Video", "فيديو"), "M8 5l11 7-11 7z")
    ];
    public static (string Key, Words Name, string Icon) TypeOf(SpecialistPost p) => Types.FirstOrDefault(t => t.Key == p.PostType) is { Key: not null } t ? t : Types[0];

    // ================= the profile families read =================

    public async Task<PublicProfileModel?> ProfileAsync(string? clientId, ApplicationUser reader)
    {
        if (string.IsNullOrEmpty(clientId)) return null;
        var who = await db.Specialists.AsNoTracking().Include(s => s.User).Include(s => s.Specialty)
            .FirstOrDefaultAsync(s => s.ClientId == clientId && s.VerificationStatus == "approved" && s.User.Status != "inactive");
        return who == null ? null : await BuildAsync(who, SpecialistLookService.Read(who), reader);
    }

    /// <param name="own">For the specialist: hidden posts too, and comments since the last visit are marked as new.</param>
    public async Task<PublicProfileModel> BuildAsync(Specialist who, ProfileLook look, ApplicationUser reader, bool own = false)
    {
        if (who.Specialty == null) await db.Entry(who).Reference(s => s.Specialty).LoadAsync();
        var posts = await db.SpecialistPosts.AsNoTracking().Where(p => p.SpecialistId == who.SpecialistId && (own || p.HiddenAt == null)).OrderByDescending(p => p.CreatedAt).ToListAsync();
        posts = posts.OrderByDescending(p => p.ClientId == look.Pinned).ToList();
        var reviews = await db.Reviews.AsNoTracking().Where(r => r.Booking.SpecialistId == who.SpecialistId).OrderByDescending(r => r.CreatedAt)
            .Select(r => new { r.Rating, r.Comment, r.CreatedAt, r.Booking.Child.DateOfBirth, Name = r.ShowName && r.User != null ? r.User.FullName : null }).ToListAsync();
        var free = (await bookings.FreeTimesAsync(who.SpecialistId, 0)).Take(2).ToList();
        var children = families.AccessibleChildren(reader.Id).Where(c => c.ArchivedAt == null).Select(c => c.ChildId);
        var waiting = await db.Bookings.AsNoTracking().Where(b => b.SpecialistId == who.SpecialistId && b.Status == BookingService.Completed && b.Review == null && children.Contains(b.ChildId))
            .OrderByDescending(b => b.SessionDate).Take(3).Select(b => new ReviewWaiting(b.ClientId, b.Child.Name, b.SessionDate)).ToListAsync();
        return new(who, PhotoOf(who), posts, reviews.Select(r => new PublicReview(r.Rating, r.Comment, r.Name, PostTalkService.From(r.DateOfBirth, r.CreatedAt), DateOnly.FromDateTime(r.CreatedAt.ToLocalTime()))).ToList(),
            look, free, SpecialistDirectory.ParseObject(who.ProfileJson)["publicProfile"] as JsonObject, await talk.OfAsync(posts, reader, own ? who.PostsSeenAt ?? DateTime.MinValue : null), waiting);
    }

    public async Task<string> OwnerOfAsync(string? post) => await db.SpecialistPosts.Where(p => p.ClientId == post).Select(p => p.Specialist.ClientId).FirstOrDefaultAsync() ?? "";

    /// <summary>The photo the specialist published: a picture stored in the profile or an https link.</summary>
    public static string? PhotoOf(Specialist s) =>
        SpecialistDirectory.ParseObject(s.ProfileJson)["publicProfile"] is JsonObject shown && shown["photo"] is JsonValue v && v.TryGetValue<string>(out var photo)
        && (photo.StartsWith("data:image/", StringComparison.Ordinal) || SpecialistPracticeService.IsPublicLink(photo)) ? photo : null;

    // ================= the specialist's own profile =================

    public Task<List<SpecialistPost>> OfAsync(int specialistId) =>
        db.SpecialistPosts.AsNoTracking().Where(p => p.SpecialistId == specialistId).OrderByDescending(p => p.CreatedAt).ToListAsync();

    private Task<SpecialistPost?> MineAsync(Specialist me, string? id) => db.SpecialistPosts.FirstOrDefaultAsync(p => p.ClientId == id && p.SpecialistId == me.SpecialistId);

    /// <param name="form">What was typed, when it could not be saved.</param>
    public async Task<PublicProfileModel> PageAsync(Specialist me, string? edit, PostInput? form = null)
    {
        var page = await BuildAsync(me, SpecialistLookService.Read(me), me.User, own: true);
        await talk.SeenAsync(me.SpecialistId);
        var typed = form != null;
        var open = page.Posts.FirstOrDefault(p => p.ClientId == (form?.Id ?? edit));
        form ??= open == null ? new PostInput { Type = Types[0].Key } : new PostInput { Id = open.ClientId, Type = open.PostType, Title = open.Title, Text = open.Caption, Video = open.VideoUrl, Colour = open.Colour, Figure = open.Figure };
        return page with { Mine = new(form, open, typed || open != null, me.User.FullName, page.Photo) };
    }

    public async Task<SpecialistPracticeService.Result> SaveAsync(Specialist me, PostInput form)
    {
        static SpecialistPracticeService.Result Bad(string english, string arabic) => SpecialistPracticeService.Result.Bad(english, arabic);
        var title = (form.Title ?? "").Trim();
        var text = (form.Text ?? "").Replace("\r\n", "\n").Trim();
        var video = (form.Video ?? "").Trim();
        if (Types.All(t => t.Key != form.Type)) return Bad("Choose the kind of post.", "اختر نوع المنشور.");
        if (title.Length is < 3 or > MaxTitle) return Bad($"Write a title of 3 to {MaxTitle} characters.", $"اكتب عنوانًا من 3 إلى {MaxTitle} حرفًا.");
        if (text.Length is < 10 or > MaxText) return Bad($"Write 10 to {MaxText} characters in the post.", $"اكتب من 10 إلى {MaxText} حرف في المنشور.");
        if (video.Length > 500 || video.Length > 0 && !SpecialistPracticeService.IsPublicLink(video)) return Bad("The video link must start with https://", "يجب أن يبدأ رابط الفيديو بـ https://");
        if (form.Type == "video" && video.Length == 0) return Bad("Add the link of the video.", "أضف رابط الفيديو.");
        if (!form.Safe) return Bad("Confirm that no child can be recognised in the post.", "أكّد أن المنشور لا يدل على أي طفل.");

        var post = await MineAsync(me, form.Id);
        if (post == null && !string.IsNullOrEmpty(form.Id)) return Bad("This post no longer exists.", "هذا المنشور لم يعد موجودًا.");
        if (post == null && await db.SpecialistPosts.CountAsync(p => p.SpecialistId == me.SpecialistId) >= MaxPosts) return Bad($"You have {MaxPosts} posts. Delete an old one first.", $"لديك {MaxPosts} منشورًا. احذف منشورًا قديمًا أولًا.");

        string? picture = null;
        if (form.Picture is { Length: > 0 } file)
        {
            (picture, var problem) = await StorePictureAsync(me.SpecialistId, file);
            if (problem != null) return problem;
        }

        var isNew = post == null;
        if (post == null) db.SpecialistPosts.Add(post = new SpecialistPost { ClientId = Guid.NewGuid().ToString("N"), SpecialistId = me.SpecialistId, CreatedAt = DateTime.UtcNow });
        var old = post.MediaUrl;
        post.Colour = SpecialistLookService.Colours.Any(c => c.Key == form.Colour) ? form.Colour : null;
        post.Figure = SpecialistLookService.Figures.Any(f => f.Key == form.Figure) ? form.Figure : null;
        (post.PostType, post.Title, post.Caption, post.VideoUrl) = (form.Type!, title, text, video.Length == 0 ? null : video);
        if (picture != null || form.RemovePicture) post.MediaUrl = picture;
        await db.SaveChangesAsync();
        if (old != post.MediaUrl) DropPicture(me.SpecialistId, old);
        if (post.HiddenAt != null) return new(true, "Saved. The post stays hidden until Rafiq shows it again.", "حُفظ. يبقى المنشور مخفيًا إلى أن يعيد رفيق إظهاره.");
        return isNew ? new(true, "Shared. Families see it on your profile now.", "نُشر. تراه العائلات الآن في ملفك.") : new(true, "The post is updated.", "تم تعديل المنشور.");
    }

    public async Task<SpecialistPracticeService.Result> DeleteAsync(Specialist me, string? id)
    {
        if (await MineAsync(me, id) is not { } post) return SpecialistPracticeService.Result.Bad("This post no longer exists.", "هذا المنشور لم يعد موجودًا.");
        // Its likes and comments go with it (answers first).
        await using var all = await db.Database.BeginTransactionAsync();
        await db.PostReactions.Where(r => r.PostId == post.PostId).ExecuteDeleteAsync();
        await db.PostComments.Where(c => c.PostId == post.PostId && c.ParentId != null).ExecuteDeleteAsync();
        await db.PostComments.Where(c => c.PostId == post.PostId).ExecuteDeleteAsync();
        db.SpecialistPosts.Remove(post);
        await db.SaveChangesAsync();
        await all.CommitAsync();
        DropPicture(me.SpecialistId, post.MediaUrl);
        return new(true, "The post is deleted.", "حُذف المنشور.");
    }

    // ================= the administrator =================

    public async Task<SpecialistPracticeService.Result> SetHiddenAsync(ApplicationUser admin, string? id, bool hide, string? reason)
    {
        var post = await db.SpecialistPosts.Include(p => p.Specialist).FirstOrDefaultAsync(p => p.ClientId == id);
        if (post == null) return SpecialistPracticeService.Result.Bad("This post no longer exists.", "هذا المنشور لم يعد موجودًا.");
        reason = (reason ?? "").Trim();
        if (hide && reason.Length is < 5 or > 500) return SpecialistPracticeService.Result.Bad("Write the reason, from 5 to 500 characters.", "اكتب السبب، من 5 إلى 500 حرف.");
        if (hide != (post.HiddenAt != null))
        {
            (post.HiddenAt, post.HiddenReason) = (hide ? DateTime.UtcNow : null, hide ? reason : null);
            db.AdminActions.Add(new AdminAction
            {
                ActionType = hide ? "post-hidden" : "post-shown", Reason = hide ? reason : post.Title, UserId = admin.Id,
                SpecialistId = post.SpecialistId, TargetUserId = post.Specialist.UserId
            });
            await db.SaveChangesAsync();
        }
        return hide ? new(true, "The post is hidden. The specialist sees the reason.", "أُخفي المنشور، ويرى الأخصائي السبب.") : new(true, "Families can see the post again.", "عاد المنشور ظاهرًا للعائلات.");
    }

    // ================= pictures =================
    // Kept in App_Data and served by FilesController, so a hidden post hides its picture too.

    private string Folder(int specialistId) => Path.Combine(env.ContentRootPath, "App_Data", "posts", specialistId.ToString());

    public string? MediaPath(SpecialistPost p) => PicturePath(p.SpecialistId, p.MediaUrl);

    public string? PicturePath(int specialistId, string? name)
    {
        if (string.IsNullOrEmpty(name) || name != Path.GetFileName(name)) return null;
        var path = Path.Combine(Folder(specialistId), name);
        return File.Exists(path) ? path : null;
    }

    public void DropPicture(int specialistId, string? name) { if (PicturePath(specialistId, name) is { } path) File.Delete(path); }

    /// <summary>Checks a picture and keeps it under a new name. The first bytes decide the type, never the name of the file.</summary>
    public async Task<(string? Name, SpecialistPracticeService.Result? Problem)> StorePictureAsync(int specialistId, IFormFile file)
    {
        if (file.Length > MaxPicture) return (null, SpecialistPracticeService.Result.Bad("Choose a picture under 4 MB.", "اختر صورة أصغر من 4 ميجابايت."));
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory);
        var bytes = memory.ToArray();
        if (Kind(bytes) is not { Length: > 0 } extension) return (null, SpecialistPracticeService.Result.Bad("Choose a PNG, JPEG or WebP picture.", "اختر صورة بصيغة PNG أو JPEG أو WebP."));
        Directory.CreateDirectory(Folder(specialistId));
        var name = Guid.NewGuid().ToString("N") + extension;
        await File.WriteAllBytesAsync(Path.Combine(Folder(specialistId), name), bytes);
        return (name, null);
    }

    private static string Kind(byte[] b) =>
        b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF ? ".jpg"
        : b.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47 }) ? ".png"
        : b.Length > 12 && b.AsSpan().StartsWith("RIFF"u8) && b.AsSpan(8).StartsWith("WEBP"u8) ? ".webp" : "";
}
