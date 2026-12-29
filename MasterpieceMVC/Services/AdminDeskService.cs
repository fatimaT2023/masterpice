using System.Globalization;
using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.ViewComponents;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

public record DeskSession(string Id, DateTime Start, int Minutes, string Specialist, string Parent, bool Online, string Status, bool Paid)
{
    public DateTime End => Start.AddMinutes(Minutes);
    public bool IsOpen => Status != BookingService.Completed && Status != BookingService.Cancelled;
    public Words Place => Online ? new("Online", "عن بُعد") : new("In person", "حضوري");
    public (Words Text, string Tone) State => Status switch
    {
        BookingService.Requested => (new("Waiting for the specialist", "ينتظر الأخصائي"), "wait"),
        BookingService.Proposed => (new("New time suggested", "اقتُرح وقت آخر"), "wait"),
        BookingService.Completed => (new("Finished", "انتهت"), "ok"),
        BookingService.Cancelled => (new("Cancelled", "ملغية"), "off"),
        _ when !Paid => (new("Waiting for payment", "بانتظار الدفع"), "wait"),
        _ => (new("Confirmed", "مؤكدة"), "ok")
    };
}

public record DeskEntry(Words What, string? About, string? Reason, string By, DateTime At, string Tone);

public record AdminHomeModel(Words Greeting, string FirstName, List<ApplicationCard> Applications, List<TicketCard> Tickets,
    int Transfers, decimal TransferSum, int Refunds, decimal RefundSum, int Reported, int Late, List<DeskSession> Today, DeskSession? Next, DeskMoney Money, int NewAccounts, List<NewPerson> People, List<DeskEntry> Log)
{
    public int Waiting => Applications.Count + Tickets.Count + Transfers + Refunds + Reported + Late;

    /// <summary>The hours drawn on the line of the day: 9 to 5, wider when a session is outside them.</summary>
    public (int From, int To) Hours => (Math.Min(9, Today.Select(s => s.Start.Hour).DefaultIfEmpty(9).Min()),
        Math.Max(17, Today.Select(s => s.End.Date > s.Start.Date ? 24 : s.End.Hour + (s.End.Minute > 0 ? 1 : 0)).DefaultIfEmpty(17).Max()));
    /// <summary>Where a time stands on that line, from 0 to 100.</summary>
    public double At(DateTime t) => Math.Clamp((t - t.Date).TotalHours - Hours.From, 0, Hours.To - Hours.From) * 100 / (Hours.To - Hours.From);

    /// <summary>Sessions at the same time go on lines under each other.</summary>
    public List<(DeskSession Session, int Lane)> Lanes() => DayLanes.Of(Today, s => s.Start, s => s.End);
}

/// <summary>What families paid this month, and where that money is now.</summary>
public record DeskMoney(decimal Paid, decimal Held, decimal Due, decimal Sent, decimal Income);
public record NewPerson(string Id, string Name, Words Kind, DateTime At);

public record ApplicationCard(string Id, string Name, Words Specialty, string Status, DateTime At)
{
    public string Initials => StaffNavViewComponent.Initials(Name);
}

public record ProofFile(Words Title, string Name, string Url, bool IsImage);
public record ReviewStep(Words Text, string Tone, string? Reason, string? By, DateTime? At);

public record ApplicationModel(ApplicationCard Card, string AccountId, string Email, string? NoticeEmail, string? Phone, string? Qualification, string? License, int Years, string? Bio,
    bool Online, bool InPerson, List<Words> Languages, decimal Fee, string Currency, List<ProofFile> Files, List<ReviewStep> Steps)
{
    public Words? Kind => Online && InPerson ? new("Online and in person", "عن بُعد وحضوري") : Online ? new("Online", "عن بُعد") : InPerson ? new("In person", "حضوري") : null;
}

public record ApprovalsModel(string Filter, string? Search, List<ApplicationCard> List, int Waiting, int Changes, int Rejected, ApplicationModel? Open);

public record TicketCard(string Id, string Name, string Email, string Role, string Category, string Subject, string Status, DateTime At, string? Last, bool LastIsOurs, string AccountId)
{
    public bool NeedsUs => Status != "resolved" && !LastIsOurs;
    public Words From => Role == "specialist" ? new("Specialist", "أخصائي") : new("Parent", "وليّ أمر");
    public Words About => Category switch
    {
        "account" => new("Account", "الحساب"), "booking" => new("Appointments", "المواعيد"), "profile" => new("Profile", "الملف"),
        "technical" => new("Technical problem", "مشكلة تقنية"), _ => new("Something else", "موضوع آخر")
    };
    public (Words Text, string Tone) State => Status switch
    {
        "new" => (new("New", "جديد"), "act"), "resolved" => (new("Solved", "محلول"), "ok"),
        _ => NeedsUs ? (new("Waiting for your reply", "ينتظر ردّك"), "act") : (new("In progress", "قيد المتابعة"), "wait")
    };
}

public record TicketLine(bool Ours, string By, string Body, DateTime At);
public record SupportModel(string Filter, string? Search, List<TicketCard> List, int OpenCount, int SolvedCount, TicketCard? Open, List<TicketLine> Lines);

public record PersonRow(string Id, string Name, string Email, string? Phone, bool IsSpecialist, bool Active, DateTime Joined, Words? Place);
public record FamilyRow(string Id, string Owner, int People, int Children, bool Plus, List<Words> Needs);
public record UsersModel(string View, string? Search, List<PersonRow> People, List<FamilyRow> Families, List<DeskEntry> Log, int PeopleCount, int ParentCount, int SpecialistCount, int OffCount, int FamilyCount, int CareCount, bool More);

public record Choice(string Id, string Name);
public record ChildCare(string Id, string Name, string Manager, bool Hold, List<Choice> Others);
public record FamilyPay(string Id, Words Name, bool Plus, List<Choice> Others);
public record AccountModel(PersonRow Person, string? SpecialistId, string? SpecialistStatus, int Upcoming, List<(string Id, Words Name)> Families, List<ChildCare> Children, List<FamilyPay> Pays, List<DeskEntry> Log);

public record FamilyPerson(string Id, string Name, string Email, Words Relation, bool Active, bool Pays);
public record FamilyModel(string Id, Words Name, List<FamilyPerson> People, List<ChildCare> Children, bool Plus, DateOnly? PlanEnds, bool Renews, bool Paused, string? AskedPayer, List<Choice> Payers,
    int Sessions, int Upcoming, decimal Paid, List<Words> Needs, List<DeskEntry> Log);

/// <summary>One line under the bell. Waits: it stays there, and is counted, until the administrator deals with it.</summary>
public record DeskNews(string Action, object? Route, string Icon, Words Title, Words Detail, DateTime? At = null, bool Waits = true);

/// <summary>
/// What the administrator's daily pages show: dashboard, approvals, support, users and families. Read from the database; drawn in Razor.
/// No page here reads a child's health record, a session note, a report or a private conversation.
/// </summary>
public class AdminDeskService(ApplicationDbContext db, SpecialistDirectory directory, FamilyService families, TeamTalkService talk)
{
    public const int PageSize = 50;
    private static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
    private static bool Has(string? text, string search) => text?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true;
    private static string? Clean(string? search) => string.IsNullOrWhiteSpace(search) ? null : search.Trim();
    private static Words FamilyName(string owner) => new(owner + "'s family", "عائلة " + owner);

    // ================= dashboard =================

    public async Task<AdminHomeModel> HomeAsync(string fullName)
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var month = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Local).ToUniversalTime();

        var waiting = (await directory.Query().AsNoTracking().Where(s => s.VerificationStatus == "pending").OrderBy(s => s.CreatedAt).ToListAsync()).Select(Card).ToList();
        var tickets = (await db.SupportTickets.AsNoTracking().Include(t => t.TicketMessages).Where(t => t.Status != "resolved").OrderBy(t => t.UpdatedAt).ToListAsync())
            .Select(Card).Where(t => t.NeedsUs).ToList();
        // The same two lists the finance page shows as waiting.
        var transfers = await db.PayoutStatements.Where(s => s.Status == "ready" || s.Status == "failed").Select(s => s.Amount).ToListAsync();
        var refunds = await db.Payments.Where(p => p.BookingId != null && p.Status == "refund_pending").Select(p => p.Amount).ToListAsync();

        var sessions = await db.Bookings.AsNoTracking().Where(b => b.SessionDate == today && b.Status != BookingService.Cancelled).OrderBy(b => b.SessionTime)
            .Select(Line).ToListAsync();
        var open = await OpenLinesAsync();
        var people = await db.Users.AsNoTracking().Where(u => u.CreatedAt >= month && !AdminIds().Contains(u.Id)).OrderByDescending(u => u.CreatedAt).Take(6)
            .Select(u => new { u.Id, u.FullName, u.CreatedAt, En = u.Specialist == null ? null : u.Specialist.Specialty.NameEn, Ar = u.Specialist == null ? null : u.Specialist.Specialty.NameAr }).ToListAsync();
        var admins = AdminIds();
        var paid = await db.Payments.Where(p => p.Status == "paid" && p.PaidAt >= month).Select(p => new { p.SubscriptionId, p.Amount, p.Commission, Net = p.SpecialistNet, Sent = p.PayoutStatus == "transferred", Due = p.PayoutStatus == "pending" && p.Booking != null && p.Booking.Status == BookingService.Completed }).ToListAsync();
        var shares = paid.Where(p => p.SubscriptionId == null).ToList();

        return new(now.Hour < 12 ? new("Good morning", "صباح الخير") : now.Hour < 17 ? new("Good afternoon", "مساء الخير") : new("Good evening", "مساء الخير"),
            StaffNavViewComponent.FirstName(fullName), waiting, tickets, transfers.Count, transfers.Sum(), refunds.Count, refunds.Sum(),
            await ReportedAsync(), open.Count(s => s.End < now), sessions.Select(Session).ToList(), open.FirstOrDefault(s => s.End >= now),
            new(paid.Sum(p => p.Amount), shares.Where(p => !p.Sent && !p.Due).Sum(p => p.Net), shares.Where(p => p.Due).Sum(p => p.Net), shares.Where(p => p.Sent).Sum(p => p.Net), paid.Sum(p => p.SubscriptionId != null ? p.Amount : p.Commission)),
            await db.Users.CountAsync(u => u.CreatedAt >= month && !admins.Contains(u.Id)),
            people.Select(u => new NewPerson(u.Id, u.FullName, u.En == null ? new("Parent", "وليّ أمر") : new(u.En, u.Ar ?? u.En), Local(u.CreatedAt))).ToList(),
            await LogAsync(db.AdminActions, 4));
    }

    // A session as the dashboard needs it: no child's name and no reason for the visit.
    private record SessionLine(string Id, DateOnly Day, TimeOnly Time, string Specialist, string Parent, string Type, string Status, bool Paid, string? Data);
    private static readonly System.Linq.Expressions.Expression<Func<Booking, SessionLine>> Line = b =>
        new SessionLine(b.ClientId, b.SessionDate, b.SessionTime, b.Specialist.User.FullName, b.User.FullName, b.ConsultationType, b.Status, b.Payments.Any(p => p.Status == "paid"), b.DataJson);
    private static DeskSession Session(SessionLine b) =>
        new(b.Id, b.Day.ToDateTime(b.Time), SpecialistDirectory.ParseObject(b.Data)["durationMinutes"] is JsonValue v && v.TryGetValue<int>(out var m) ? m : 60, b.Specialist, b.Parent, b.Type == "online", b.Status, b.Paid);

    private async Task<List<DeskSession>> OpenLinesAsync() =>
        (await db.Bookings.AsNoTracking().Where(b => b.Status != BookingService.Completed && b.Status != BookingService.Cancelled).OrderBy(b => b.SessionDate).ThenBy(b => b.SessionTime).Select(Line).ToListAsync()).Select(Session).ToList();
    private Task<int> ReportedAsync() => db.PostComments.CountAsync(c => c.HiddenAt == null && db.PostReactions.Any(r => r.CommentId == c.CommentId && r.Kind == "report"));

    /// <summary>The small numbers beside the menu (StaffNavViewComponent).</summary>
    public async Task<Dictionary<string, int>> CountsAsync() => new()
    {
        ["SpecialistApprovals"] = await db.Specialists.CountAsync(s => s.VerificationStatus == "pending"),
        ["Comments"] = await ReportedAsync(),
        ["TeamMessages"] = await talk.NewForTeamAsync(),
        ["SupportRequests"] = await db.SupportTickets.CountAsync(t => t.Status == "new")
    };

    /// <summary>The bell in the top bar: what waits for the administrator, then who joined this week.</summary>
    public async Task<List<DeskNews>> NewsAsync()
    {
        var news = new List<DeskNews>();
        var applications = await directory.Query().AsNoTracking().Where(s => s.VerificationStatus == "pending").OrderBy(s => s.CreatedAt).ToListAsync();
        news.AddRange(applications.Select(Card).Select(a => new DeskNews("SpecialistApprovals", new { application = a.Id }, StaffMenu.Shield, new("Wants to join as a specialist", "طلب انضمام أخصائي"), new(a.Name, a.Name), a.At)));

        var tickets = await db.SupportTickets.AsNoTracking().Include(t => t.TicketMessages).Where(t => t.Status != "resolved").OrderBy(t => t.UpdatedAt).ToListAsync();
        news.AddRange(tickets.Select(Card).Where(t => t.NeedsUs).Select(t => new DeskNews("SupportRequests", new { ticket = t.Id }, StaffMenu.Help, new("Question waiting for a reply", "سؤال ينتظر ردًا"), new(t.Subject, t.Subject), t.At)));

        var late = (await OpenLinesAsync()).Count(s => s.End < DateTime.Now);
        if (late > 0) news.Add(new("BookingsManagement", new { view = "late" }, StaffMenu.Calendar, new("Sessions whose time passed", "جلسات مضى وقتها"), new(Words.Sessions(late).English + " not answered or not finished", Words.Sessions(late).Arabic + " بلا رد أو لم تُنهَ")));
        var reported = await ReportedAsync();
        if (reported > 0) news.Add(new("Comments", null, StaffMenu.Message, new("Reported comments", "تعليقات عليها بلاغ"), new(reported + " to check", "للمراجعة: " + reported)));
        var refunds = await db.Payments.Where(p => p.BookingId != null && p.Status == "refund_pending").Select(p => p.Amount).ToListAsync();
        if (refunds.Count > 0) news.Add(new("BillingManagement", new { view = "todo" }, StaffMenu.Wallet, new("Money to return to families", "مبالغ تُسترجع للعائلات"), Jod(refunds.Sum())));
        var transfers = await db.PayoutStatements.Where(s => s.Status == "ready" || s.Status == "failed").Select(s => s.Amount).ToListAsync();
        if (transfers.Count > 0) news.Add(new("BillingManagement", new { view = "todo" }, StaffMenu.Wallet, new("Monthly transfers to send", "تحويلات شهرية بانتظارك"), Jod(transfers.Sum())));
        var letters = await db.TeamMessages.AsNoTracking().Where(m => !m.FromTeam && m.ReadAt == null).OrderByDescending(m => m.TeamMessageId).Select(m => new { m.Specialist.ClientId, m.Specialist.User.FullName, m.SentAt }).ToListAsync();
        news.AddRange(letters.GroupBy(m => m.ClientId).Select(g => new DeskNews("TeamMessages", new { who = g.Key }, StaffMenu.Message, new("Message from a specialist", "رسالة من أخصائي"), new(g.First().FullName, g.First().FullName), Local(g.First().SentAt))));

        var admins = AdminIds();
        var week = DateTime.UtcNow.AddDays(-7);
        var joined = await db.Users.AsNoTracking().Where(u => u.CreatedAt >= week && !admins.Contains(u.Id)).OrderByDescending(u => u.CreatedAt).Take(6).Select(u => new { u.Id, u.FullName, u.CreatedAt }).ToListAsync();
        news.AddRange(joined.Select(u => new DeskNews("UserAccount", new { id = u.Id }, StaffMenu.Person, new("New account", "حساب جديد"), new(u.FullName, u.FullName), Local(u.CreatedAt), false)));
        return news;
    }
    private static Words Jod(decimal n) => new(n.ToString("0.##") + " JOD", n.ToString("0.##") + " د.أ");

    private IQueryable<string> AdminIds() =>
        from r in db.UserRoles join role in db.Roles on r.RoleId equals role.Id where role.Name == AppRoles.Admin select r.UserId;

    // ================= applications =================

    private static ApplicationCard Card(Specialist s) => new(s.ClientId, s.User.FullName, new(s.Specialty.NameEn, s.Specialty.NameAr), s.VerificationStatus, Local(s.CreatedAt));

    public async Task<ApprovalsModel> ApprovalsAsync(string? filter, string? search, string? id)
    {
        search = Clean(search);
        var all = await directory.Query().AsNoTracking().Where(s => s.VerificationStatus == "pending" || s.VerificationStatus == "needs_changes" || s.VerificationStatus == "rejected")
            .OrderBy(s => s.CreatedAt).ToListAsync();
        var open = id == null ? null : all.FirstOrDefault(s => s.ClientId == id);
        filter = filter is "needs_changes" or "rejected" ? filter : filter == null && open != null ? open.VerificationStatus : "pending";
        var list = all.Where(s => s.VerificationStatus == filter && (search == null || Has(s.User.FullName, search) || Has(s.User.Email, search) || Has(s.Specialty.NameEn, search) || Has(s.Specialty.NameAr, search))).ToList();
        if (filter == "rejected") list.Reverse();
        open = list.FirstOrDefault(s => s.ClientId == id) ?? (id == null ? list.FirstOrDefault() : null);
        return new(filter, search, list.Select(Card).ToList(), all.Count(s => s.VerificationStatus == "pending"), all.Count(s => s.VerificationStatus == "needs_changes"),
            all.Count(s => s.VerificationStatus == "rejected"), open == null ? null : Details(open));
    }

    internal ApplicationModel Details(Specialist s)
    {
        var profile = SpecialistDirectory.ParseObject(s.ProfileJson);
        var files = new List<ProofFile>();
        foreach (var (key, title) in new[] { ("licenseProof", new Words("License", "الترخيص")), ("qualificationProof", new Words("Qualification", "المؤهل العلمي")) })
            if (directory.ProofPath(s, key) != null)
                files.Add(new(title, Text(profile["_proofs"]?[key]?["name"]) ?? key, $"/files/credential/{Uri.EscapeDataString(s.ClientId)}/{key}", Text(profile["_proofs"]?[key]?["type"])?.StartsWith("image/") == true));
        var steps = (SpecialistDirectory.ParseObject(s.ReviewJson)["reviewHistory"] as JsonArray ?? []).OfType<JsonObject>().Select(h =>
        {
            var (words, tone) = Decision(Text(h["status"]));
            return new ReviewStep(words, tone, Text(h["reason"]), Text(h["by"]), DateTime.TryParse(Text(h["at"]), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at) ? Local(at) : null);
        }).Reverse().ToList();
        return new(Card(s), s.UserId, s.User.Email ?? "", Text(profile["notificationEmail"]), s.User.PhoneNumber, s.Qualification, s.LicenseNumber, s.ExperienceYears, s.Bio, s.OffersOnline, s.OffersInPerson,
            s.SpecialistLanguages.Select(l => l.Language == "ar" ? new Words("Arabic", "العربية") : l.Language == "en" ? new Words("English", "الإنجليزية") : new Words(SpecialistDirectory.LanguageName(l.Language), SpecialistDirectory.LanguageName(l.Language))).ToList(),
            s.SessionFee, string.IsNullOrEmpty(s.Currency) ? "JOD" : s.Currency, files, steps);
    }

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s : null;

    public static (Words Text, string Tone) Decision(string? status) => status switch
    {
        "approved" => (new("Approved", "معتمد"), "ok"), "rejected" => (new("Rejected", "مرفوض"), "off"),
        "needs_changes" => (new("Changes requested", "طُلب تعديل"), "wait"), "suspended" => (new("Suspended", "موقوف"), "off"),
        _ => (new("Waiting for review", "بانتظار المراجعة"), "act")
    };

    // ================= support =================

    private static TicketCard Card(SupportTicket t)
    {
        var last = t.TicketMessages.OrderBy(m => m.CreatedAt).ThenBy(m => m.TicketMessageId).LastOrDefault();
        return new(t.ClientId ?? "", t.Name ?? "", t.Email ?? "", t.RequesterRole, t.Category, t.Subject, t.Status, Local(t.UpdatedAt), last?.Body, last?.AuthorRole == "admin", t.UserId);
    }

    public async Task<SupportModel> SupportAsync(string? filter, string? search, string? id)
    {
        search = Clean(search);
        var rows = (await db.SupportTickets.AsNoTracking().Include(t => t.TicketMessages).ThenInclude(m => m.User).AsSplitQuery().Where(t => t.ClientId != null).OrderByDescending(t => t.UpdatedAt).Take(500).ToListAsync())
            .Select(t => (Row: t, Card: Card(t))).ToList();
        var asked = rows.FirstOrDefault(x => x.Card.Id == id);
        filter = filter is "open" or "resolved" ? filter : asked.Card?.Status == "resolved" ? "resolved" : "open";
        var list = rows.Where(x => (x.Card.Status == "resolved") == (filter == "resolved") &&
            (search == null || Has(x.Card.Subject, search) || Has(x.Card.Name, search) || Has(x.Card.Email, search) || Has(x.Card.Id, search))).ToList();
        // The ones that wait for an answer come first, the oldest of them on top.
        list = [.. list.Where(x => x.Card.NeedsUs).OrderBy(x => x.Card.At), .. list.Where(x => !x.Card.NeedsUs)];
        var open = id == null ? list.FirstOrDefault() : asked;
        return new(filter, search, list.Select(x => x.Card).ToList(), rows.Count(x => x.Card.Status != "resolved"), rows.Count(x => x.Card.Status == "resolved"), open.Card,
            open.Row == null ? [] : open.Row.TicketMessages.OrderBy(m => m.CreatedAt).ThenBy(m => m.TicketMessageId).Select(m => new TicketLine(m.AuthorRole == "admin", m.User.FullName, m.Body, Local(m.CreatedAt))).ToList());
    }

    // ================= users and families =================

    private async Task<List<PersonRow>> PeopleAsync(string? onlyId = null)
    {
        var admins = AdminIds();
        var users = await db.Users.AsNoTracking().Include(u => u.Specialist!).ThenInclude(s => s.Specialty).Where(u => !admins.Contains(u.Id) && (onlyId == null || u.Id == onlyId)).OrderByDescending(u => u.CreatedAt).ToListAsync();
        var homes = (await db.FamilyMembers.AsNoTracking().Where(m => onlyId == null || m.UserId == onlyId).Select(m => new { m.UserId, Owner = m.Family.User.FullName, Mine = m.Family.UserId == m.UserId }).ToListAsync())
            .GroupBy(m => m.UserId).ToDictionary(g => g.Key, g => g.OrderBy(m => m.Mine ? 0 : 1).First().Owner);
        return users.Select(u => new PersonRow(u.Id, u.FullName, u.Email ?? "", u.PhoneNumber, u.Specialist != null, u.Status != "inactive", Local(u.CreatedAt),
            u.Specialist != null ? new(u.Specialist.Specialty.NameEn, u.Specialist.Specialty.NameAr) : homes.TryGetValue(u.Id, out var owner) ? FamilyName(owner) : null)).ToList();
    }

    public async Task<UsersModel> UsersAsync(string? view, string? search, bool everything)
    {
        view = view is "parents" or "specialists" or "inactive" or "families" or "care" or "log" ? view : "people";
        search = Clean(search);
        var people = await PeopleAsync();
        var homes = await FamiliesAsync();
        var shown = view switch { "parents" => people.Where(p => !p.IsSpecialist), "specialists" => people.Where(p => p.IsSpecialist), "inactive" => people.Where(p => !p.Active), "people" => people, _ => [] };
        if (search != null) shown = shown.Where(p => Has(p.Name, search) || Has(p.Email, search) || Has(p.Phone, search) || Has(p.Place?.English, search) || Has(p.Place?.Arabic, search));
        var rows = shown.ToList();
        var kin = homes.Where(f => (view == "families" || (view == "care" && f.Row.Needs.Count > 0)) && (search == null || f.Names.Any(n => Has(n, search)))).Select(f => f.Row).ToList();
        var more = !everything && Math.Max(rows.Count, kin.Count) > PageSize;
        return new(view, search, more ? rows.Take(PageSize).ToList() : rows, more ? kin.Take(PageSize).ToList() : kin, view == "log" ? await LogAsync(db.AdminActions, everything ? 500 : PageSize) : [],
            people.Count, people.Count(p => !p.IsSpecialist), people.Count(p => p.IsSpecialist), people.Count(p => !p.Active), homes.Count, homes.Count(f => f.Row.Needs.Count > 0), more || (view == "log" && !everything && await db.AdminActions.CountAsync() > PageSize));
    }

    private IQueryable<Family> FamilyQuery() => db.Families.AsNoTracking().AsSplitQuery()
        .Include(f => f.User).Include(f => f.BillingUser).Include(f => f.FamilyMembers).ThenInclude(m => m.User).Include(f => f.Children).ThenInclude(c => c.PrimaryManager)
        .Include(f => f.Subscriptions).ThenInclude(s => s.Plan).Include(f => f.BillingTransfers).ThenInclude(t => t.ToUser);

    private static Subscription? Plan(Family f)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return f.Subscriptions.Where(s => s.Status == "active" && s.Plan.MonthlyPrice > 0 && (s.EndDate == null || s.EndDate >= today)).OrderByDescending(s => s.StartDate).FirstOrDefault();
    }

    private static ApplicationUser Manager(Family f, Child c) => c.PrimaryManager ?? f.User;
    private static bool OnHold(Family f, Child c) => c.ArchivedAt == null && (c.ResponsibilityHold || Manager(f, c).Status == "inactive");

    private static List<Words> Needs(Family f)
    {
        var needs = new List<Words>();
        if (f.Children.Any(c => OnHold(f, c))) needs.Add(new("A child needs a main caregiver", "طفل يحتاج مقدّم رعاية رئيسيًا"));
        if (f.BillingPaused || ((f.BillingUser ?? f.User).Status == "inactive" && Plan(f) != null)) needs.Add(new("Nobody manages the payments", "لا أحد يدير الدفعات"));
        return needs;
    }

    private async Task<List<(FamilyRow Row, List<string> Names)>> FamiliesAsync() =>
        (await FamilyQuery().OrderBy(f => f.User.FullName).ToListAsync()).Select(f => (
            new FamilyRow(FamilyService.FamilyClientId(f), f.User.FullName, People(f).Count, f.Children.Count(c => c.ArchivedAt == null), Plan(f) != null, Needs(f)),
            People(f).SelectMany(p => new[] { p.Name, p.Email }).Concat(f.Children.Select(c => c.Name)).ToList())).ToList();

    private static List<FamilyPerson> People(Family f)
    {
        var payer = FamilyService.BillingUserId(f);
        return f.FamilyMembers.Select(m => (m.User, m.Relationship)).Append((f.User, "parent")).DistinctBy(m => m.Item1.Id).OrderBy(m => m.Item1.Id == f.UserId ? 0 : 1)
            .Select(m => new FamilyPerson(m.Item1.Id, m.Item1.FullName, m.Item1.Email ?? "", SessionParent.KinName(m.Item2), m.Item1.Status != "inactive", m.Item1.Id == payer)).ToList();
    }

    // Who may become the main caregiver: the owner, and those who accepted an invitation for this child (AdminPeopleService checks it again).
    private async Task<Dictionary<int, List<Choice>>> CaregiversAsync(IEnumerable<int> childIds)
    {
        var admins = AdminIds();
        var ids = childIds.ToList();
        var owners = await db.Children.Where(c => ids.Contains(c.ChildId)).Select(c => new { c.ChildId, User = c.Family.User }).ToListAsync();
        var invited = await db.FamilyInvitations.Where(i => ids.Contains(i.ChildId) && i.Status == "accepted" && i.AcceptedUserId != null).Select(i => new { i.ChildId, User = i.AcceptedUser! }).ToListAsync();
        var staff = await admins.ToListAsync();
        return owners.Concat(invited).Where(x => x.User.Status != "inactive" && !staff.Contains(x.User.Id)).GroupBy(x => x.ChildId)
            .ToDictionary(g => g.Key, g => g.DistinctBy(x => x.User.Id).Select(x => new Choice(x.User.Id, x.User.FullName)).ToList());
    }

    public async Task<AccountModel?> AccountAsync(string? id)
    {
        if (string.IsNullOrEmpty(id) || (await PeopleAsync(id)).FirstOrDefault() is not { } person) return null;
        var homes = await FamilyQuery().Where(f => f.UserId == id || f.BillingUserId == id || f.FamilyMembers.Any(m => m.UserId == id)).ToListAsync();
        var managed = homes.SelectMany(f => f.Children.Where(c => c.ArchivedAt == null && Manager(f, c).Id == id).Select(c => (f, c))).ToList();
        var others = await CaregiversAsync(managed.Select(x => x.c.ChildId));
        var specialist = await db.Specialists.AsNoTracking().Where(s => s.UserId == id).Select(s => new { s.SpecialistId, s.ClientId, s.VerificationStatus }).FirstOrDefaultAsync();
        var today = DateOnly.FromDateTime(DateTime.Now);
        var ahead = await db.Bookings.CountAsync(b => b.SessionDate >= today && b.Status != BookingService.Completed && b.Status != BookingService.Cancelled &&
            (specialist != null ? b.SpecialistId == specialist.SpecialistId : b.UserId == id));
        return new(person, specialist?.ClientId, specialist?.VerificationStatus, ahead,
            homes.Select(f => (FamilyService.FamilyClientId(f), FamilyName(f.User.FullName))).ToList(),
            managed.Select(x => new ChildCare(x.c.ClientId, x.c.Name, person.Name, OnHold(x.f, x.c), others.GetValueOrDefault(x.c.ChildId, []).Where(o => o.Id != id).ToList())).ToList(),
            homes.Where(f => FamilyService.BillingUserId(f) == id).Select(f => new FamilyPay(FamilyService.FamilyClientId(f), FamilyName(f.User.FullName), Plan(f) != null,
                People(f).Where(p => p.Active && p.Id != id).Select(p => new Choice(p.Id, p.Name)).ToList())).ToList(),
            await LogAsync(db.AdminActions.Where(a => a.TargetUserId == id), 20));
    }

    public async Task<FamilyModel?> FamilyAsync(string? id)
    {
        if (await families.FindFamilyByClientIdAsync(id) is not { } found) return null;
        var f = await FamilyQuery().FirstAsync(x => x.FamilyId == found.FamilyId);
        var kids = f.Children.Where(c => c.ArchivedAt == null).OrderBy(c => c.CreatedAt).ToList();
        var choices = await CaregiversAsync(kids.Select(c => c.ChildId));
        var people = People(f);
        var plan = Plan(f);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var sessions = await db.Bookings.Where(b => b.Child.FamilyId == f.FamilyId && b.Status != BookingService.Cancelled).Select(b => new { b.Status, b.SessionDate }).ToListAsync();
        var paid = await db.Payments.Where(p => p.Status == "paid" && ((p.Booking != null && p.Booking.Child.FamilyId == f.FamilyId) || (p.Subscription != null && p.Subscription.FamilyId == f.FamilyId))).SumAsync(p => (decimal?)p.Amount) ?? 0;
        var userIds = people.Select(p => p.Id).ToList();
        var marks = kids.Select(c => c.ClientId).Append(id!).ToList();
        var log = (await db.AdminActions.AsNoTracking().Include(a => a.User).Include(a => a.TargetUser).Where(a => a.DetailsJson != null || (a.TargetUserId != null && userIds.Contains(a.TargetUserId))).OrderByDescending(a => a.CreatedAt).Take(1000).ToListAsync())
            .Where(a => (a.TargetUserId != null && userIds.Contains(a.TargetUserId)) || marks.Any(m => a.DetailsJson!.Contains('"' + m + '"'))).Take(20).Select(Entry).ToList();
        return new(id!, FamilyName(f.User.FullName), people,
            kids.Select(c => new ChildCare(c.ClientId, c.Name, Manager(f, c).FullName, OnHold(f, c), choices.GetValueOrDefault(c.ChildId, []).Where(o => c.ResponsibilityHold || o.Id != Manager(f, c).Id).ToList())).ToList(),
            plan != null, plan?.EndDate, plan is { CancelAtPeriodEnd: false }, f.BillingPaused, f.BillingTransfers.FirstOrDefault(t => t.Status == "pending")?.ToUser.FullName,
            people.Where(p => p.Active && (!p.Pays || f.BillingPaused)).Select(p => new Choice(p.Id, p.Name)).ToList(),
            sessions.Count(s => s.Status == BookingService.Completed), sessions.Count(s => s.Status != BookingService.Completed && s.SessionDate >= today), paid, Needs(f), log);
    }

    // ================= decisions already made =================

    private static async Task<List<DeskEntry>> LogAsync(IQueryable<AdminAction> from, int take) =>
        (await from.AsNoTracking().Include(a => a.User).Include(a => a.TargetUser).OrderByDescending(a => a.CreatedAt).Take(take).ToListAsync()).Select(Entry).ToList();

    private static DeskEntry Entry(AdminAction a)
    {
        var (words, tone) = a.ActionType switch
        {
            "specialist-approved" => (new Words("Specialist approved", "اعتماد أخصائي"), "ok"),
            "specialist-rejected" => (new Words("Application rejected", "رفض طلب انضمام"), "off"),
            "specialist-needs_changes" => (new Words("Changes requested", "طلب تعديل"), "wait"),
            "specialist-suspended" => (new Words("Specialist suspended", "إيقاف أخصائي"), "off"),
            "account-deactivated" => (new Words("Account deactivated", "إيقاف حساب"), "off"),
            "account-deleted" => (new Words("Account deleted", "حذف حساب"), "off"),
            "email-sent" => (new Words("Email sent", "إرسال بريد"), "ok"),
            "password-link-sent" => (new Words("Password link sent", "إرسال رابط كلمة السر"), "ok"),
            "account-reactivated" => (new Words("Account reactivated", "إعادة تفعيل حساب"), "ok"),
            "primary-caregiver-assigned" => (new Words("Main caregiver changed", "تغيير مقدّم الرعاية الرئيسي"), "ok"),
            "billing-transfer-requested" => (new Words("Asked to manage payments", "طلب تولّي الدفعات"), "wait"),
            "specialist-invited" => (new Words("Specialist invited", "دعوة أخصائي"), "ok"),
            "parent-invited" => (new Words("Parent invited", "دعوة وليّ أمر"), "ok"),
            "session-cancelled" => (new Words("Session cancelled", "إلغاء جلسة"), "off"),
            "payout-transferred" => (new Words("Monthly transfer to a specialist", "تحويل شهري لأخصائي"), "ok"),
            "payment-refunded" => (new Words("Refund recorded", "تسجيل استرجاع"), "ok"),
            "post-hidden" => (new Words("Specialist's post hidden", "إخفاء منشور لأخصائي"), "off"),
            "comment-hidden" => (new Words("Comment under a post hidden", "إخفاء تعليق على منشور"), "off"),
            "comment-kept" => (new Words("Comment under a post kept", "إبقاء تعليق على منشور"), "ok"),
            "cover-removed" => (new Words("Specialist's cover picture removed", "إزالة صورة غلاف لأخصائي"), "off"),
            "post-shown" => (new Words("Specialist's post shown again", "إعادة إظهار منشور لأخصائي"), "ok"),
            "commission-changed" => (new Words("Commission changed", "تغيير العمولة"), "wait"),
            "ai-knowledge-updated" => (new Words("Assistant knowledge changed", "تعديل معرفة المساعد"), "wait"),
            "ai-safety-updated" => (new Words("Assistant safety rules changed", "تعديل قواعد أمان المساعد"), "wait"),
            "content-updated" => (new Words("Content for families changed", "تعديل محتوى العائلات"), "wait"),
            _ => (new Words("Site settings changed", "تعديل إعدادات الموقع"), "wait")
        };
        // Payments and content keep a record number here, not a reason someone wrote.
        var reason = a.ActionType is "payout-transferred" or "payment-refunded" or "content-updated" or "site-changed" ? null : a.Reason == "Reactivated" ? null : a.Reason;
        return new(words, a.TargetUser?.FullName, reason, a.User.FullName, Local(a.CreatedAt), tone);
    }
}
