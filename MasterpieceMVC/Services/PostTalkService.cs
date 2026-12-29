using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.ViewComponents;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <param name="Name">The name to show, or null for a family that did not want to.</param>
/// <param name="From">"Family of a 3-year-old".</param>
/// <param name="Author">Written by the specialist whose post it is.</param>
/// <param name="Off">What to show instead of the text: deleted, or hidden by an administrator.</param>
public record CommentView(PostComment It, string? Name, Words From, bool Mine, bool Author, bool New, int Likes, bool Liked, bool Reported, Words? Off, List<CommentView> Answers);

/// <summary>Likes and comments of one post, as one reader sees them.</summary>
public record PostTalk(string Post, bool Parent, string Me, int Likes, bool Liked, bool Saved, int Count, List<CommentView> Comments)
{
    public int New => Comments.Sum(c => (c.New ? 1 : 0) + c.Answers.Count(a => a.New));
    /// <summary>What went wrong with the last comment, with the text that was typed.</summary>
    public Words? Problem { get; init; }
    public string? Typed { get; init; }
    public string? TypedUnder { get; init; }
}

/// <summary>A post with everything its card needs.</summary>
public record PostCard(SpecialistPost Post, Specialist Who, string? Photo, PostTalk Talk)
{
    /// <summary>True for the specialist who wrote it: the card gets edit and delete.</summary>
    public bool Own { get; init; }
}

public class CommentInput
{
    public string? Post { get; set; }
    public string? Under { get; set; }
    public string? Text { get; set; }
    public bool Named { get; set; }
    public string? Child { get; set; }
}

public record AdminComment(PostComment It, int Reports);
public record AdminCommentsModel(string View, string? Search, List<AdminComment> List, int Reported, int Hidden, int All);

/// <summary>Likes, saved posts and comments. Parents write under every shown post; a specialist only under their own.</summary>
public class PostTalkService(ApplicationDbContext db, FamilyService families, NotificationService notices)
{
    public const int MaxText = 500, PerHour = 15;

    // ================= reading =================

    /// <param name="seen">For the specialist: comments after this moment are marked as new.</param>
    public async Task<Dictionary<int, PostTalk>> OfAsync(IReadOnlyCollection<SpecialistPost> posts, ApplicationUser me, DateTime? seen = null)
    {
        var ids = posts.Select(p => p.PostId).ToList();
        var comments = await db.PostComments.AsNoTracking().Include(c => c.User).Where(c => ids.Contains(c.PostId)).OrderBy(c => c.CreatedAt).ToListAsync();
        var reactions = await db.PostReactions.AsNoTracking().Where(r => ids.Contains(r.PostId)).ToListAsync();
        var own = posts.Select(p => p.SpecialistId).Distinct().ToList();
        var writers = await db.Specialists.Where(s => own.Contains(s.SpecialistId)).ToDictionaryAsync(s => s.SpecialistId, s => s.UserId);
        var mineAsSpecialist = writers.ContainsValue(me.Id);
        return posts.ToDictionary(p => p.PostId, p =>
        {
            var here = reactions.Where(r => r.PostId == p.PostId).ToList();
            var all = comments.Where(c => c.PostId == p.PostId).ToList();
            CommentView? See(PostComment c)
            {
                var answers = all.Where(a => a.ParentId == c.CommentId).Select(See).OfType<CommentView>().ToList();
                var mine = c.UserId == me.Id;
                var off = c.HiddenAt != null;
                // What is gone stays only as a line above its answers. Its writer still reads why it was hidden.
                if (off && answers.Count == 0 && !(mine && c.HiddenReason != null)) return null;
                var likes = here.Where(r => r.CommentId == c.CommentId && r.Kind == "like").ToList();
                var author = c.UserId == writers.GetValueOrDefault(p.SpecialistId);
                return new(c, author || c.ShowName ? c.User.FullName : null, From(c.ChildBorn, c.CreatedAt), mine, author, seen != null && !mine && !off && c.CreatedAt > seen,
                    likes.Count, likes.Any(r => r.UserId == me.Id), here.Any(r => r.CommentId == c.CommentId && r.Kind == "report" && r.UserId == me.Id),
                    !off ? null : c.HiddenReason == null ? new("This comment was deleted.", "انحذف هالتعليق.")
                        : mine ? new("Rafiq hid your comment: " + c.HiddenReason, "أخفى فريق رفيق تعليقكم: " + c.HiddenReason) : new("Rafiq hid this comment.", "أخفى فريق رفيق هالتعليق."), answers);
            }
            var likes = here.Where(r => r.CommentId == null && r.Kind == "like").ToList();
            return new PostTalk(p.ClientId, !mineAsSpecialist, me.FullName, likes.Count, likes.Any(r => r.UserId == me.Id), here.Any(r => r.CommentId == null && r.Kind == "save" && r.UserId == me.Id),
                all.Count(c => c.HiddenAt == null), all.Where(c => c.ParentId == null).Select(See).OfType<CommentView>().ToList());
        });
    }

    /// <summary>One post again, after a like or a comment.</summary>
    public async Task<PostTalk?> OneAsync(ApplicationUser me, string? post) => await OpenAsync(me, post) is { } p ? (await OfAsync([p], me))[p.PostId] : null;

    /// <summary>"Family of a 2-year-old": the age when it was written.</summary>
    public static Words From(DateOnly? child, DateTime at)
    {
        if (child is not { } born) return new("A parent", "حدا من الأهل");
        var on = DateOnly.FromDateTime(at);
        var years = on.Year - born.Year - ((on.Month, on.Day).CompareTo((born.Month, born.Day)) < 0 ? 1 : 0);
        return years switch
        {
            < 1 => new("Family of a baby under 1", "أهل طفل عمره أقل من سنة"),
            1 => new("Family of a 1-year-old", "أهل طفل عمره سنة"),
            2 => new("Family of a 2-year-old", "أهل طفل عمره سنتين"),
            _ => new($"Family of a {years}-year-old", $"أهل طفل عمره {years} {(years <= 10 ? "سنين" : "سنة")}")
        };
    }

    public async Task<List<PostCard>> SavedAsync(ApplicationUser me)
    {
        var posts = await Shown().Where(p => db.PostReactions.Any(r => r.PostId == p.PostId && r.CommentId == null && r.Kind == "save" && r.UserId == me.Id))
            .OrderByDescending(p => p.CreatedAt).Take(60).ToListAsync();
        var talk = await OfAsync(posts, me);
        return posts.Select(p => new PostCard(p, p.Specialist, SpecialistPostService.PhotoOf(p.Specialist), talk[p.PostId])).ToList();
    }

    private IQueryable<SpecialistPost> Shown() => db.SpecialistPosts.AsNoTracking().Include(p => p.Specialist).ThenInclude(s => s.User).Include(p => p.Specialist).ThenInclude(s => s.Specialty)
        .Where(p => p.HiddenAt == null && p.Specialist.VerificationStatus == "approved" && p.Specialist.User.Status != "inactive");

    // A post this account may take part in. A specialist has only their own posts.
    private async Task<SpecialistPost?> OpenAsync(ApplicationUser me, string? id)
    {
        var post = await Shown().FirstOrDefaultAsync(p => p.ClientId == id);
        return post == null || post.Specialist.UserId != me.Id && await db.Specialists.AnyAsync(s => s.UserId == me.Id) ? null : post;
    }

    // ================= taking part =================

    /// <summary>Gives a like, a save or a report, or takes it back.</summary>
    public async Task<bool> ReactAsync(ApplicationUser me, string? postId, string? commentId, string? kind)
    {
        if (await OpenAsync(me, postId) is not { } post) return false;
        int? comment = null;
        if (!string.IsNullOrEmpty(commentId))
        {
            var c = await db.PostComments.AsNoTracking().FirstOrDefaultAsync(x => x.ClientId == commentId && x.PostId == post.PostId && x.HiddenAt == null);
            if (c == null || kind is not ("like" or "report") || kind == "report" && c.UserId == me.Id) return false;
            comment = c.CommentId;
        }
        else if (kind is not ("like" or "save")) return false;

        var given = await db.PostReactions.FirstOrDefaultAsync(r => r.PostId == post.PostId && r.CommentId == comment && r.UserId == me.Id && r.Kind == kind);
        if (given != null) db.PostReactions.Remove(given);
        else db.PostReactions.Add(new PostReaction { PostId = post.PostId, CommentId = comment, UserId = me.Id, Kind = kind });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); }   // Two quick clicks: the first one counts.
        return true;
    }

    /// <returns>What is wrong with the comment, or null when it was saved.</returns>
    public async Task<Words?> WriteAsync(ApplicationUser me, CommentInput form)
    {
        if (await OpenAsync(me, form.Post) is not { } post) return new("This post is not available now.", "هالمنشور مش متاح هلأ.");
        var author = post.Specialist.UserId == me.Id;
        var text = (form.Text ?? "").Replace("\r\n", "\n").Trim();
        if (text.Length is < 2 or > MaxText) return new($"Write 2 to {MaxText} characters.", $"اكتبوا من 2 إلى {MaxText} حرف.");
        // Nobody may read a comment in time.
        if (!author && UrgentWords.Found(text)) return new("If a child is in danger now, call 911. Nobody may read a comment in time.", "إذا في طفل بخطر هلأ، اتصلوا على 911. التعليق ممكن ما ينقرأ بسرعة.");
        PostComment? above = null;
        if (!string.IsNullOrEmpty(form.Under))
        {
            above = await db.PostComments.AsNoTracking().FirstOrDefaultAsync(c => c.ClientId == form.Under && c.PostId == post.PostId && c.ParentId == null && c.HiddenAt == null);
            if (above == null) return new("This comment is no longer here.", "هالتعليق ما عاد موجود.");
        }
        var hour = DateTime.UtcNow.AddHours(-1);
        if (!author && await db.PostComments.CountAsync(c => c.UserId == me.Id && c.CreatedAt > hour) >= PerHour) return new("You wrote many comments. Try again in an hour.", "كتبتوا تعليقات كثيرة. جربوا بعد ساعة.");

        var children = families.AccessibleChildren(me.Id).Where(c => c.ArchivedAt == null);
        var born = author ? null : await children.OrderByDescending(c => c.ClientId == form.Child).ThenBy(c => c.ChildId).Select(c => (DateOnly?)c.DateOfBirth).FirstOrDefaultAsync();
        var comment = new PostComment { ClientId = Guid.NewGuid().ToString("N"), PostId = post.PostId, ParentId = above?.CommentId, UserId = me.Id, Body = text, ShowName = author || form.Named, ChildBorn = born, CreatedAt = DateTime.UtcNow };
        db.PostComments.Add(comment);
        await db.SaveChangesAsync();

        // The specialist sees new comments beside "Posts" in the menu; a parent gets a notice.
        if (above != null && above.UserId != me.Id && above.UserId != post.Specialist.UserId)
            await notices.ForUserAsync(above.UserId, "message", "New reply to your comment", author ? me.FullName + " replied to your comment." : "Another family replied to your comment.",
                "SpecialistProfile?specialist=" + Uri.EscapeDataString(post.Specialist.ClientId) + "#c-" + comment.ClientId);
        return null;
    }

    /// <summary>The writer takes a comment back.</summary>
    public async Task<bool> RemoveAsync(ApplicationUser me, string? id)
    {
        var comment = await db.PostComments.FirstOrDefaultAsync(c => c.ClientId == id && c.UserId == me.Id);
        if (comment == null) return false;
        db.PostReactions.RemoveRange(await db.PostReactions.Where(r => r.CommentId == comment.CommentId).ToListAsync());
        if (await db.PostComments.AnyAsync(c => c.ParentId == comment.CommentId)) (comment.Body, comment.HiddenAt, comment.HiddenReason) = ("", DateTime.UtcNow, null);
        else db.PostComments.Remove(comment);
        await db.SaveChangesAsync();
        return true;
    }

    // ================= the specialist =================

    public Task<int> NewAsync(string userId) => db.PostComments.CountAsync(c => c.HiddenAt == null && c.UserId != userId && c.Post.Specialist.UserId == userId
        && (c.Post.Specialist.PostsSeenAt == null || c.CreatedAt > c.Post.Specialist.PostsSeenAt));

    public Task SeenAsync(int specialistId) => db.Specialists.Where(s => s.SpecialistId == specialistId).ExecuteUpdateAsync(u => u.SetProperty(s => s.PostsSeenAt, DateTime.UtcNow));

    // ================= the administrator =================

    private IQueryable<PostComment> Reported() => db.PostComments.Where(c => c.HiddenAt == null && db.PostReactions.Any(r => r.CommentId == c.CommentId && r.Kind == "report"));

    public async Task<AdminCommentsModel> ListAsync(string? view, string? search)
    {
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        IQueryable<PostComment> Like(IQueryable<PostComment> q) => search == null ? q : q.Where(c => c.Body.Contains(search) || c.User.FullName.Contains(search) || c.Post.Title.Contains(search) || c.Post.Specialist.User.FullName.Contains(search));
        var reported = Like(Reported());
        var hidden = Like(db.PostComments.Where(c => c.HiddenAt != null && c.HiddenReason != null));
        var shown = Like(db.PostComments.Where(c => c.HiddenAt == null));
        var counts = (Reported: await reported.CountAsync(), Hidden: await hidden.CountAsync(), All: await shown.CountAsync());
        view = view is "reported" or "hidden" or "all" ? view : counts.Reported > 0 ? "reported" : "all";
        var list = await (view == "reported" ? reported : view == "hidden" ? hidden : shown).AsNoTracking().Include(c => c.User).Include(c => c.Post).ThenInclude(p => p.Specialist).ThenInclude(s => s.User)
            .OrderByDescending(c => c.CreatedAt).Take(100).ToListAsync();
        var ids = list.Select(c => c.CommentId).ToList();
        var reports = await db.PostReactions.Where(r => r.Kind == "report" && r.CommentId != null && ids.Contains(r.CommentId.Value)).GroupBy(r => r.CommentId!.Value).ToDictionaryAsync(g => g.Key, g => g.Count());
        return new(view, search, list.Select(c => new AdminComment(c, reports.GetValueOrDefault(c.CommentId))).ToList(), counts.Reported, counts.Hidden, counts.All);
    }

    /// <param name="hide">False shows a hidden comment again, or keeps a reported one and clears its reports.</param>
    public async Task<SpecialistPracticeService.Result> DecideAsync(ApplicationUser admin, string? id, bool hide, string? reason)
    {
        var c = await db.PostComments.Include(x => x.Post).FirstOrDefaultAsync(x => x.ClientId == id && (x.HiddenAt == null || x.HiddenReason != null));
        if (c == null) return SpecialistPracticeService.Result.Bad("This comment is no longer here.", "هذا التعليق لم يعد موجودًا.");
        reason = (reason ?? "").Trim();
        if (hide && reason.Length is < 5 or > 400) return SpecialistPracticeService.Result.Bad("Write the reason, from 5 to 400 characters.", "اكتب السبب، من 5 إلى 400 حرف.");
        (c.HiddenAt, c.HiddenReason) = (hide ? DateTime.UtcNow : null, hide ? reason : null);
        db.PostReactions.RemoveRange(await db.PostReactions.Where(r => r.CommentId == c.CommentId && r.Kind == "report").ToListAsync());
        db.AdminActions.Add(new AdminAction { ActionType = hide ? "comment-hidden" : "comment-kept", Reason = hide ? reason : null, UserId = admin.Id, SpecialistId = c.Post.SpecialistId, TargetUserId = c.UserId });
        await db.SaveChangesAsync();
        return hide ? new(true, "The comment is hidden. Its writer sees the reason.", "أُخفي التعليق، ويرى كاتبه السبب.") : new(true, "The comment stays for everyone.", "يبقى التعليق ظاهرًا للجميع.");
    }
}
