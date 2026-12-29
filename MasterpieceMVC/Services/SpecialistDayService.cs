using System.Globalization;
using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.ViewComponents;
using Microsoft.AspNetCore.Html;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>A sentence in both languages. The page shows the one that is chosen (staff-nav.css).</summary>
public record Words(string English, string Arabic) : IHtmlContent
{
    public void WriteTo(TextWriter writer, System.Text.Encodings.Web.HtmlEncoder encoder)
    {
        writer.Write("<span class=\"sn-en\">"); encoder.Encode(writer, English);
        writer.Write("</span><span class=\"sn-ar\">"); encoder.Encode(writer, Arabic);
        writer.Write("</span>");
    }

    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB"), Ar = CultureInfo.GetCultureInfo("ar-JO");

    public static Words Date(DateOnly d, string format = "dddd d MMMM") => new(d.ToString(format, En), d.ToString(format, Ar));

    public static Words Time(TimeOnly t) =>
        new(BookingService.TimeText(t), t.ToString("h:mm", CultureInfo.InvariantCulture) + (t.Hour < 12 ? " ص" : " م"));

    /// <summary>"Today", "Tomorrow", or the date.</summary>
    public static Words Day(DateOnly d)
    {
        var date = Date(d);
        return (d.DayNumber - DateOnly.FromDateTime(DateTime.Now).DayNumber) switch
        {
            0 => new("Today", "اليوم"),
            1 => new("Tomorrow", "غدًا"),
            -1 => new("Yesterday", "أمس"),
            _ => date
        };
    }

    /// <summary>Counts in the grammar of each language: 1 session, 2 sessions / جلسة، جلستان، 3 جلسات، 11 جلسة.</summary>
    public static Words Sessions(int n) => new(n + (n == 1 ? " session" : " sessions"), Count(n, "جلسة واحدة", "جلستان", "جلسات", "جلسة"));
    public static Words Minutes(int n) => new(n + (n == 1 ? " minute" : " minutes"), Count(n, "دقيقة واحدة", "دقيقتين", "دقائق", "دقيقة"));
    public static Words Requests(int n) => new(n + (n == 1 ? " request" : " requests"), Count(n, "طلب واحد", "طلبان", "طلبات", "طلبًا"));

    public static Words Families(int n) => new(n + (n == 1 ? " child" : " children"), Count(n, "طفل واحد", "طفلان", "أطفال", "طفلًا"));
    public static Words Entries(int n) => new(n + (n == 1 ? " new entry" : " new entries"), Count(n, "تدوينة جديدة", "تدوينتان جديدتان", "تدوينات جديدة", "تدوينة جديدة"));

    public static Words Money(decimal n)
    {
        var text = n.ToString("0.##", CultureInfo.InvariantCulture);
        return new(text + " JOD", text + " د.أ");
    }

    public static Words Years(int n) => n == 0 ? new("Under a year", "أقل من سنة") : new(n + (n == 1 ? " year" : " years"), Count(n, "سنة", "سنتان", "سنوات", "سنة"));

    /// <summary>"3 years 2 months" / "3 سنوات وشهران".</summary>
    /// <param name="on">The age on that day; today when it is not given.</param>
    public static Words Age(DateOnly born, DateOnly? on = null)
    {
        var today = on ?? DateOnly.FromDateTime(DateTime.Now);
        var all = Math.Max(0, (today.Year - born.Year) * 12 + today.Month - born.Month - (today.Day < born.Day ? 1 : 0));
        var (years, months) = (all / 12, all % 12);
        string En(int n, string one) => n + " " + one + (n == 1 ? "" : "s");
        var ar = new List<string>();
        if (years > 0) ar.Add(Count(years, "سنة", "سنتان", "سنوات", "سنة"));
        if (months > 0 || years == 0) ar.Add(months == 0 ? "أقل من شهر" : Count(months, "شهر", "شهران", "أشهر", "شهرًا"));
        return new(all == 0 ? "under a month" : string.Join(" ", new[] { years > 0 ? En(years, "year") : null, months > 0 ? En(months, "month") : null }.Where(x => x != null)), string.Join(" و", ar));
    }

    private static string Count(int n, string one, string two, string few, string many) => n switch
    {
        1 => one, 2 => two, _ when n % 100 is >= 3 and <= 10 => n + " " + few, _ => n + " " + many
    };
}

/// <summary>The adult behind a booking: who asked for it, or who paid.</summary>
public record SessionParent(string Id, string Name, Words Kin)
{
    public static SessionParent Of(ApplicationUser who, Family? family) => new(who.Id, who.FullName, KinName(family?.FamilyMembers.FirstOrDefault(m => m.UserId == who.Id)?.Relationship));

    public static Words KinName(string? relationship) => relationship switch
    {
        "mother" => new("Mother", "الأم"), "father" => new("Father", "الأب"), "guardian" => new("Guardian", "وصيّ"), null or "parent" => new("Parent", "وليّ أمر"), _ => new("Family member", "فرد من العائلة")
    };
}

public enum SessionState { Requested, RequestLate, Proposed, Unpaid, Ready, ToClose, Missed, ReportDue, Done, Declined, Cancelled }

/// <summary>One appointment as the specialist's pages show it.</summary>
public record DaySession(string Id, string ChildId, string Child, DateTime Start, int Minutes, bool Online, string? Reason, SessionState State, decimal Net, DateTime? ProposedStart)
{
    public SessionParent? AskedBy { get; init; }
    public SessionParent? PaidBy { get; init; }

    public DateOnly Date => DateOnly.FromDateTime(Start);
    public TimeOnly Time => TimeOnly.FromDateTime(Start);
    public DateTime End => Start.AddMinutes(Minutes);
    public string Initial => Child.Length == 0 ? "?" : Child[..1].ToUpperInvariant();
    public Words Place => Online ? new("Online", "عن بُعد") : new("In person", "حضوري");

    public bool IsRequest => State is SessionState.Requested or SessionState.RequestLate;
    public bool IsAhead => State is SessionState.Proposed or SessionState.Unpaid or SessionState.Ready or SessionState.ToClose;
    public bool IsPast => State is SessionState.ReportDue or SessionState.Done or SessionState.Missed;
    public bool IsOff => State is SessionState.Declined or SessionState.Cancelled;

    /// <summary>The video room opens 15 minutes before the session and closes an hour after it (shared/meeting-room.js has the same rule).</summary>
    public bool CanJoin => Online && State is SessionState.Ready or SessionState.ToClose
        && DateTime.Now >= Start.AddMinutes(-15) && DateTime.Now <= End.AddHours(1);

    public Words Status => State switch
    {
        SessionState.Requested => new("Waiting for your answer", "ينتظر ردّك"),
        SessionState.RequestLate => new("The time has passed", "مضى وقت الطلب"),
        SessionState.Proposed => new("New time sent to the family", "أرسلت وقتًا جديدًا للعائلة"),
        SessionState.Unpaid => new("Waiting for payment", "بانتظار الدفع"),
        SessionState.Ready => new("Confirmed", "مؤكد"),
        SessionState.ToClose => DateTime.Now < End ? new("Now", "الآن") : new("Did it take place?", "هل تمّت الجلسة؟"),
        SessionState.Missed => new("Not paid in time", "لم يُدفع في الوقت"),
        SessionState.ReportDue => new("Report to write", "تقرير بانتظارك"),
        SessionState.Done => new("Report sent", "أُرسل التقرير"),
        SessionState.Declined => new("You declined", "اعتذرت عنه"),
        _ => new("Cancelled", "ملغي")
    };

    /// <summary>Colour of the status: act (needs the specialist), ok, wait (needs the family) or off.</summary>
    public string Tone => State switch
    {
        SessionState.Requested or SessionState.RequestLate or SessionState.ReportDue or SessionState.ToClose => "act",
        SessionState.Ready or SessionState.Done => "ok",
        SessionState.Proposed or SessionState.Unpaid => "wait",
        _ => "off"
    };
}

/// <summary>A child and the four steps of the work with the family.</summary>
public record DayFamily(int FamilyId, SessionParent? Parent, string Child, DaySession Open, bool Accepted, bool Met, bool Reported, bool Tried, string? HomeNote);

public record DashboardModel(Words Greeting, string FirstName, DaySession? Next, List<DaySession> Today, List<DaySession> Requests, List<DaySession> ToClose,
    List<DaySession> ReportsDue, int Unread, string? UnreadChild, int FollowUps, (DateOnly Day, int Count)[] Week, int MonthSessions, decimal MonthNet, string Currency, List<DayFamily> Families, TimeOnly? From, TimeOnly? To)
{
    /// <summary>The one thing the top of the page asks for: a session of the coming day, then what waits for an answer, then the next session.</summary>
    public (string Kind, DaySession? Session) Step
    {
        get
        {
            if (Next is { State: not SessionState.Unpaid } && (Next.CanJoin || Next.Start <= DateTime.Now.AddHours(24))) return ("session", Next);
            if (ToClose.Count > 0) return ("close", ToClose[0]);
            if (Requests.Count > 0) return ("request", Requests.OrderBy(r => r.State == SessionState.RequestLate).First());
            if (ReportsDue.Count > 0) return ("report", ReportsDue[0]);
            return Next != null ? ("session", Next) : ("free", null);
        }
    }

    /// <summary>The hours drawn on the line of today: the working hours and every session.</summary>
    public (int First, int Last) Hours => (Math.Min(From?.Hour ?? 9, Today.Select(s => s.Start.Hour).DefaultIfEmpty(9).Min()),
        Math.Max(To is { } t ? t.Hour + (t.Minute > 0 ? 1 : 0) : 17, Today.Select(s => s.End.Date > s.Start.Date ? 24 : s.End.Hour + (s.End.Minute > 0 ? 1 : 0)).DefaultIfEmpty(17).Max()));
    /// <summary>Where an hour stands on that line, from 0 to 100.</summary>
    public double At(double hour) => Math.Clamp(hour - Hours.First, 0, Hours.Last - Hours.First) * 100 / (Hours.Last - Hours.First);


    public bool NothingWaiting => Requests.Count + ToClose.Count + ReportsDue.Count + Unread + FollowUps == 0;
}

public record BookingsModel(string Filter, string? Search, List<DaySession> Requests, List<DaySession> Sessions, int CurrentCount, int RequestCount, int PastCount, int OffCount, bool More);

public record ScheduleDay(DateOnly Date, TimeOnly? From, TimeOnly? To, List<DaySession> Sessions);

public record ScheduleModel(DateOnly Start, ScheduleDay[] Days, int FirstHour, int LastHour)
{
    public bool IsThisWeek => Days.Any(d => d.Date == DateOnly.FromDateTime(DateTime.Now));
    public int Count => Days.Sum(d => d.Sessions.Count);
}

/// <summary>Sessions at the same time stand beside each other: which lane each one takes.</summary>
public static class DayLanes
{
    public static List<(T Session, int Lane)> Of<T>(IEnumerable<T> sessions, Func<T, DateTime> start, Func<T, DateTime> end)
    {
        var ends = new List<DateTime>();
        var list = new List<(T, int)>();
        foreach (var s in sessions.OrderBy(start))
        {
            var lane = ends.FindIndex(e => e <= start(s));
            if (lane < 0) { lane = ends.Count; ends.Add(end(s)); } else ends[lane] = end(s);
            list.Add((s, lane));
        }
        return list;
    }
}

/// <summary>What the dashboard, bookings and schedule pages of a specialist show. Read from the database; the pages are drawn in Razor.</summary>
public class SpecialistDayService(ApplicationDbContext db)
{
    public Task<Specialist> MeAsync(string userId) => db.Specialists.Include(s => s.User).FirstAsync(s => s.UserId == userId);

    internal async Task<List<(Booking Row, DaySession Card)>> SessionsAsync(int specialistId)
    {
        var rows = await db.Bookings.AsNoTracking().AsSplitQuery().Where(b => b.SpecialistId == specialistId)
            .Include(b => b.User).Include(b => b.Child).ThenInclude(c => c.Family).ThenInclude(f => f.FamilyMembers)
            .Include(b => b.Payments).ThenInclude(p => p.User).Include(b => b.Report!).ThenInclude(r => r.ReportFollowUps).ThenInclude(f => f.FollowUpResponses)
            .ToListAsync();
        return rows.Select(b => (b, Card(b))).ToList();
    }

    internal static DaySession Card(Booking b)
    {
        var data = SpecialistDirectory.ParseObject(b.DataJson);
        var start = b.SessionDate.ToDateTime(b.SessionTime);
        var minutes = data["durationMinutes"] is JsonValue v && v.TryGetValue<int>(out var m) ? m : 60;
        var paid = b.Payments.FirstOrDefault(p => p.Status == "paid");
        var late = start <= DateTime.Now;
        var state = b.Status switch
        {
            BookingService.Requested => late ? SessionState.RequestLate : SessionState.Requested,
            BookingService.Proposed => SessionState.Proposed,
            BookingService.Completed => b.Report is { Status: "submitted" } ? SessionState.Done : SessionState.ReportDue,
            BookingService.Cancelled => data["declinedAt"] != null ? SessionState.Declined : SessionState.Cancelled,
            _ => paid == null ? (late ? SessionState.Missed : SessionState.Unpaid) : late ? SessionState.ToClose : SessionState.Ready
        };
        DateTime? proposed = data["proposal"] is JsonObject p && BookingService.TryDate(p["date"]?.ToString(), out var day)
            && BookingService.TryTime(p["time"]?.ToString(), out var time) ? day.ToDateTime(time) : null;
        return new(b.ClientId, b.Child.ClientId, b.Child.Name, start, minutes, b.ConsultationType == "online",
            string.IsNullOrWhiteSpace(b.Reason) ? null : b.Reason, state, paid?.SpecialistNet ?? 0, state == SessionState.Proposed ? proposed : null)
        {
            AskedBy = Parent(b.User), PaidBy = Parent(paid?.User)
        };

        // Known only when the query brought the people along.
        SessionParent? Parent(ApplicationUser? who) => who == null ? null : SessionParent.Of(who, b.Child.Family);
    }

    public async Task<DashboardModel> DashboardAsync(Specialist me)
    {
        var all = await SessionsAsync(me.SpecialistId);
        var cards = all.Select(x => x.Card).OrderBy(c => c.Start).ToList();
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);

        // My sessions of today, and the one to prepare for.
        bool Mine(DaySession c) => c.State is SessionState.Ready or SessionState.Unpaid or SessionState.ToClose;
        var next = cards.FirstOrDefault(c => Mine(c) && c.End > now);

        // Messages the specialist has not opened yet, newest conversation first.
        var talks = (await db.Conversations.AsNoTracking().Where(t => t.SpecialistId == me.SpecialistId).Include(t => t.Child).Include(t => t.Messages).ToListAsync())
            .OrderByDescending(t => t.UpdatedAt).Select(t => (t.Child.Name, Count: MessagingService.UnreadBySpecialist(t, me))).Where(t => t.Count > 0).ToList();
        var followUps = await db.CareConnections.CountAsync(c => c.SpecialistId == me.SpecialistId && c.Status == "pending");

        var month = all.Where(x => x.Row.Status == BookingService.Completed && x.Card.Date.Year == today.Year && x.Card.Date.Month == today.Month).ToList();
        var week = Enumerable.Range(0, 7).Select(today.AddDays).Select(d => (d, cards.Count(c => c.Date == d && Mine(c)))).ToArray();

        var families = all.GroupBy(x => x.Card.ChildId).Select(g =>
        {
            var mine = g.OrderBy(x => x.Card.Start).ToList();
            var last = mine.SelectMany(x => x.Row.Report?.ReportFollowUps ?? []).OrderByDescending(f => f.UpdatedAt).FirstOrDefault();
            // The page to open: what needs an answer, then the next session, then the latest one.
            var open = mine.FirstOrDefault(x => x.Card.Tone == "act").Card ?? mine.FirstOrDefault(x => x.Card.IsAhead).Card ?? mine[^1].Card;
            return new DayFamily(mine[0].Row.Child.FamilyId, open.AskedBy, mine[0].Card.Child, open,
                mine.Any(x => !x.Card.IsRequest && !x.Card.IsOff),
                mine.Any(x => x.Row.Status == BookingService.Completed),
                mine.Any(x => x.Card.State == SessionState.Done),
                last != null && (!string.IsNullOrWhiteSpace(last.Note) || last.FollowUpResponses.Any(r => r.Status != "planned")),
                string.IsNullOrWhiteSpace(last?.Note) ? null : last.Note);
        }).Where(f => !f.Open.IsOff).OrderBy(f => f.Open.Tone == "act" ? 0 : 1).ThenByDescending(f => f.Open.Start).Take(6).ToList();

        var hours = await db.SpecialistAvailabilities.AsNoTracking().Where(a => a.SpecialistId == me.SpecialistId && a.DayOfWeek == today.DayOfWeek).ToListAsync();
        Words greeting = now.Hour < 12 ? new("Good morning", "صباح الخير") : now.Hour < 17 ? new("Good afternoon", "مساء الخير") : new("Good evening", "مساء الخير");
        return new(greeting, StaffNavViewComponent.FirstName(me.User.FullName), next,
            cards.Where(c => c.Date == today && !c.IsOff && !c.IsRequest && c.State is not (SessionState.Proposed or SessionState.Missed)).ToList(),
            cards.Where(c => c.IsRequest).ToList(),
            cards.Where(c => c.State == SessionState.ToClose && c.End <= now).ToList(),
            cards.Where(c => c.State == SessionState.ReportDue).ToList(),
            talks.Sum(t => t.Count), talks.FirstOrDefault().Name, followUps, week,
            month.Count, month.Sum(x => x.Card.Net), string.IsNullOrEmpty(me.Currency) ? "JOD" : me.Currency, families,
            hours.Count == 0 ? null : hours.Min(h => h.StartTime), hours.Count == 0 ? null : hours.Max(h => h.EndTime));
    }

    public const int PageSize = 30;

    /// <param name="filter">upcoming (requests and what is ahead), requested, completed or cancelled.</param>
    public async Task<BookingsModel> BookingsAsync(Specialist me, string? filter, string? search, bool everything)
    {
        filter = filter is "requested" or "completed" or "cancelled" ? filter : "upcoming";
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var cards = (await SessionsAsync(me.SpecialistId)).Select(x => x.Card)
            .Where(c => search == null || c.Child.Contains(search, StringComparison.CurrentCultureIgnoreCase) || (c.AskedBy?.Name ?? "").Contains(search, StringComparison.CurrentCultureIgnoreCase) || (c.Reason ?? "").Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(c => c.Start).ToList();
        var requests = cards.Where(c => c.IsRequest).ToList();
        var list = filter switch
        {
            "requested" => [],
            "completed" => cards.Where(c => c.IsPast).Reverse().ToList(),
            "cancelled" => cards.Where(c => c.IsOff).Reverse().ToList(),
            _ => cards.Where(c => c.IsAhead).ToList()
        };
        var more = !everything && list.Count > PageSize;
        return new(filter, search, filter is "upcoming" or "requested" ? requests : [], more ? list.Take(PageSize).ToList() : list,
            cards.Count(c => c.IsAhead) + requests.Count, requests.Count, cards.Count(c => c.IsPast), cards.Count(c => c.IsOff), more);
    }

    /// <summary>One week, from Sunday, with the working hours behind the sessions.</summary>
    public async Task<ScheduleModel> ScheduleAsync(Specialist me, DateOnly any)
    {
        var start = any.AddDays(-(int)any.DayOfWeek);
        var cards = (await SessionsAsync(me.SpecialistId)).Select(x => x.Card)
            .Where(c => c.Date >= start && c.Date < start.AddDays(7) && !c.IsOff).OrderBy(c => c.Start).ToList();
        var hours = await db.SpecialistAvailabilities.AsNoTracking().Where(a => a.SpecialistId == me.SpecialistId).ToListAsync();
        var days = Enumerable.Range(0, 7).Select(start.AddDays).Select(d =>
        {
            var work = hours.Where(h => h.DayOfWeek == d.DayOfWeek).ToList();
            return new ScheduleDay(d, work.Count == 0 ? null : work.Min(h => h.StartTime), work.Count == 0 ? null : work.Max(h => h.EndTime), cards.Where(c => c.Date == d).ToList());
        }).ToArray();
        // The hours drawn: working hours and every session, 9 to 5 when there is neither.
        var from = days.Where(d => d.From != null).Select(d => d.From!.Value.Hour).Concat(cards.Select(c => c.Start.Hour)).DefaultIfEmpty(9).Min();
        var to = days.Where(d => d.To != null).Select(d => d.To!.Value.Hour + (d.To!.Value.Minute > 0 ? 1 : 0))
            .Concat(cards.Select(c => c.End.Date > c.Start.Date ? 24 : c.End.Hour + (c.End.Minute > 0 ? 1 : 0))).DefaultIfEmpty(17).Max();
        return new(start, days, from, Math.Max(to, from + 4));
    }
}
