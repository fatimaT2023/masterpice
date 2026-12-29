using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>
/// The specialist's bell and the small numbers in the menu, counted from the database.
/// The subjects a specialist turned off in Settings stay out of the bell; the numbers in the menu stay.
/// </summary>
public class SpecialistNewsService(ApplicationDbContext db, SpecialistDayService day, PostTalkService posts, PayoutService payouts, TeamTalkService team)
{
    public record Summary(Dictionary<string, int> Counts, List<DeskNews> News);

    // The side bar and the tabs ask in the same request.
    private Summary? _now;

    public async Task<Summary> ReadAsync(string userId)
    {
        if (_now != null) return _now;
        if (await db.Specialists.AsNoTracking().Include(s => s.User).FirstOrDefaultAsync(s => s.UserId == userId) is not { } me) return _now = new([], []);
        var on = SpecialistPracticeService.NoticesOf(me);
        var all = await day.SessionsAsync(me.SpecialistId);
        var cards = all.Select(x => x.Card).OrderBy(c => c.Start).ToList();
        var requests = cards.Where(c => c.IsRequest).ToList();
        var toClose = cards.Where(c => c.State == SessionState.ToClose && c.End <= DateTime.Now).ToList();
        var reports = cards.Where(c => c.State == SessionState.ReportDue).ToList();
        var talks = (await db.Conversations.AsNoTracking().Where(t => t.SpecialistId == me.SpecialistId).Include(t => t.Child).Include(t => t.Messages).ToListAsync())
            .Select(t => (Talk: t, Count: MessagingService.UnreadBySpecialist(t, me))).Where(t => t.Count > 0).OrderByDescending(t => t.Talk.UpdatedAt).ToList();
        var followUps = await db.CareConnections.AsNoTracking().Where(c => c.SpecialistId == me.SpecialistId && c.Status == "pending").OrderByDescending(c => c.RequestedAt).Select(c => new { c.Child.Name, c.RequestedAt }).ToListAsync();
        var (comments, statements, letters) = (await posts.NewAsync(userId), await payouts.ToAnswerAsync(userId), await team.NewForSpecialistAsync(userId));

        var news = new List<DeskNews>();
        void Session(DaySession c, string icon, Words title, bool waits = true) => news.Add(new("BookingDetails", new { booking = c.Id }, icon, title, Same(c.Child), c.Start, waits));
        if (on["newBooking"]) foreach (var c in requests) Session(c, StaffMenu.Check, new("New booking request", "طلب حجز جديد"));
        if (on["reminders"]) foreach (var c in toClose) Session(c, StaffMenu.Clock, new("Did the session take place?", "هل تمّت الجلسة؟"));
        if (on["reportFollowUp"]) foreach (var c in reports) Session(c, StaffMenu.Book, new("Report to write", "تقرير بانتظارك"));
        foreach (var (t, n) in talks) news.Add(new("Messages", new { thread = t.ClientId }, StaffMenu.Message, n == 1 ? new("New message", "رسالة جديدة") : new($"{n} new messages", $"رسائل جديدة ({n})"), Same(t.Child.Name), Local(t.UpdatedAt)));
        foreach (var f in followUps) news.Add(new("FollowUp", null, StaffMenu.Heart, new("Asks for ongoing follow-up", "طلب متابعة مستمرة"), Same(f.Name), Local(f.RequestedAt)));
        if (statements > 0) news.Add(new("Earnings", null, StaffMenu.Wallet, new("Your monthly statement is ready", "كشفك الشهري جاهز"), new("Check it and approve", "راجعه ووافق عليه")));
        if (letters > 0) news.Add(new("TeamMessages", null, StaffMenu.Message, new("Message from the RAFIQ team", "رسالة من فريق رفيق"), new("Open to read it", "افتحها لقراءتها")));
        if (comments > 0) news.Add(new("Posts", null, StaffMenu.Picture, new("New comments on your posts", "تعليقات جديدة على منشوراتك"), new(comments.ToString(), comments.ToString())));

        // Good to know, nothing to do.
        var week = DateTime.UtcNow.AddDays(-7);
        if (on["reminders"]) foreach (var c in cards.Where(c => c.State == SessionState.Ready && c.Date <= DateOnly.FromDateTime(DateTime.Now).AddDays(1))) Session(c, StaffMenu.Calendar, new("Session soon", "جلسة قريبة"), false);
        if (on["bookingChanges"]) foreach (var (row, c) in all.Where(x => x.Card.State == SessionState.Cancelled && x.Row.UpdatedAt >= week)) Session(c, StaffMenu.History, new("Session cancelled", "أُلغيت جلسة"), false);
        if (on["earnings"])
            foreach (var s in await db.PayoutStatements.AsNoTracking().Where(s => s.SpecialistId == me.SpecialistId && s.Status == "paid" && s.PaidAt >= week).Select(s => new { s.Amount, s.PaidAt }).ToListAsync())
                news.Add(new("Earnings", null, StaffMenu.Wallet, new("Monthly transfer sent", "وصل التحويل الشهري"), Words.Money(s.Amount), Local(s.PaidAt!.Value), false));

        return _now = new(new()
        {
            ["SpecialistBookings"] = requests.Count, ["Clients"] = reports.Count, ["Messages"] = talks.Sum(t => t.Count), ["FollowUp"] = followUps.Count,
            ["Posts"] = comments, ["Earnings"] = statements, ["TeamMessages"] = letters
        }, news);
    }

    private static Words Same(string text) => new(text, text);
    private static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
}
