using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.ViewComponents;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>The dates a page looks at: this month, the last 30 days, this year, chosen dates, or everything.</summary>
public record Period(string Key, DateOnly? From, DateOnly? To)
{
    public static Period Read(string? key, DateOnly? from, DateOnly? to, string standard)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (key is not ("month" or "30" or "year" or "all" or "dates")) key = standard;
        if (key == "dates" && from == null && to == null) key = standard;
        if (from > to) (from, to) = (to, from);
        return key switch
        {
            "all" => new(key, null, null),
            "30" => new(key, today.AddDays(-29), today),
            "year" => new(key, new(today.Year, 1, 1), today),
            "dates" => new(key, from, to),
            _ => new("month", new(today.Year, today.Month, 1), today)
        };
    }

    public bool Holds(DateOnly? day) => (From == null && To == null) || (day is { } d && (From == null || d >= From) && (To == null || d <= To));
    public bool Holds(DateTime? local) => Holds(local is { } t ? DateOnly.FromDateTime(t) : (DateOnly?)null);

    /// <summary>The same number of days, just before. Nothing to compare with when a side is open.</summary>
    public Period? Before => From is { } f && To is { } t ? new("dates", f.AddDays(f.DayNumber - t.DayNumber - 1), f.AddDays(-1)) : null;

    public Words Text => (From, To) switch
    {
        ({ } f, { } t) when f == t => Words.Date(f, "d MMMM yyyy"),
        ({ } f, { } t) => Join(Words.Date(f, f.Year == t.Year ? "d MMMM" : "d MMMM yyyy"), " – ", Words.Date(t, "d MMMM yyyy")),
        ({ } f, null) => Join(new("Since", "منذ"), " ", Words.Date(f, "d MMMM yyyy")),
        (null, { } t) => Join(new("Until", "حتى"), " ", Words.Date(t, "d MMMM yyyy")),
        _ => new("Since the site opened", "منذ افتتاح الموقع")
    };
    private static Words Join(Words a, string between, Words b) => new(a.English + between + b.English, a.Arabic + between + b.Arabic);
}

/// <summary>What the period chooser needs (Views/Admin/_DeskPeriod.cshtml).</summary>
public record PeriodPicker(string Action, string? View, string? Search, Period Period, string? Show = null);

/// <summary>"I sent the money" (Views/Admin/_DeskSettle.cshtml).</summary>
public record DeskSettle(string Box, string To, SessionPay Session, string? Back);
public record MonthChart(string Id, Words Title, List<MonthBar> Months, bool Money);
public record ShareChart(string Id, Words Title, Words About, List<Share> Parts, string? More);

public record Visit(string Id, DateTime Start, int Minutes, string SpecialistId, string Specialist, Words Specialty, string Child, string ParentId, string Parent, bool Online, decimal Price,
    string Status, bool Declined, bool Paid, string SpecialistAccount)
{
    public DateTime End => Start.AddMinutes(Minutes);
    public Words Place => Online ? new("Online", "عن بُعد") : new("In person", "حضوري");
    public bool IsOpen => Status != BookingService.Completed && Status != BookingService.Cancelled;
    /// <summary>Its time passed and nobody finished it.</summary>
    public bool IsLate => IsOpen && End < DateTime.Now;
    public (Words Text, string Tone) State => Status switch
    {
        BookingService.Completed => (new("Finished", "انتهت"), "ok"),
        BookingService.Cancelled => Declined ? (new("Declined", "اعتذر الأخصائي"), "off") : (new("Cancelled", "ملغية"), "off"),
        BookingService.Requested => IsLate ? (new("Never answered", "بقي بلا رد"), "act") : (new("Waiting for the specialist", "ينتظر الأخصائي"), "wait"),
        BookingService.Proposed => IsLate ? (new("New time, not answered", "وقت آخر بلا رد"), "act") : (new("New time suggested", "اقتُرح وقت آخر"), "wait"),
        _ when !Paid => IsLate ? (new("Time passed, not paid", "مضى وقتها ولم تُدفع"), "act") : (new("Waiting for payment", "بانتظار الدفع"), "wait"),
        _ => IsLate ? (new("Not finished yet", "لم تُنهَ بعد"), "act") : (new("Confirmed", "مؤكدة"), "ok")
    };
}
public record VisitsModel(string View, string? Search, List<Visit> List, int Ahead, int Late, int Done, int Off, bool More);

public record SessionPay(Visit Visit, decimal Amount, decimal Commission, decimal Rate, decimal Net, string Status, string? Payout, DateTime? PaidAt, string? Reference, bool Tried, DateTime? SentAt, DateTime? ReturnedAt)
{
    /// <summary>The money goes back to the family, so nobody earns from this session.</summary>
    public bool GoesBack => Status is "refund_pending" or "refunded";
    public bool RefundDue => Status == "refund_pending";
    public bool TransferDue => Status == "paid" && Payout == "pending" && Visit.Status == BookingService.Completed;
    public (Words Text, string Tone) State => Status switch
    {
        "refund_pending" => (new("Refund to send", "استرجاع بانتظارك"), "act"),
        "refunded" => (new("Refunded", "أُعيد المبلغ"), "off"),
        _ when Payout == "transferred" => (new("Transferred", "حُوّل"), "ok"),
        _ when TransferDue => (new("In the monthly transfer", "ضمن التحويل الشهري"), "wait"),
        _ => (new("Held until the session", "محفوظ حتى الجلسة"), "wait")
    };
}
public record PlanRow(string FamilyId, string Owner, string Plan, DateOnly Start, DateOnly? End, Words State, string Tone, decimal Paid, DateTime? PaidAt, string? Reference);
public record MonthBar(DateOnly Month, decimal Value);
public record FinanceModel(string View, string? Search, Period Period, decimal Income, decimal FromSessions, decimal FromPlans, decimal FamiliesPaid, decimal Owed, List<MonthBar> Months,
    List<SessionPay> Refunds, PayoutsModel Payouts, List<SessionPay> Sessions, List<PlanRow> Plans, int SessionCount, int PlanCount, decimal Rate, bool More)
{
    public int Todo => Refunds.Count + Payouts.Todo;
}

public record VisitRecordModel(Visit Visit, DateTime AskedAt, Words? EndedBy, DateTime? EndedAt, SessionPay? Pay, bool ReportSent, int? Stars, string? FamilyId, string? TeamReason);

public record TeamRow(string Id, string AccountId, string Name, string Email, Words Specialty, decimal Fee, int Held, int Ahead, double? Stars, int Reviews, bool Working, bool AccountActive)
{
    public string Initials => StaffNavViewComponent.Initials(Name);
}
public record TeamModel(string View, string? Search, List<TeamRow> List, int Working, int Suspended, int Applying);
public record TeamMemberModel(TeamRow Row, ApplicationModel File, string? WhySuspended, List<SpecialistPost> Posts, bool HasCover);

public record Measure(string Key, Words Name, Words Value, Words? Was, int Way);
public record Share(Words Name, int Count);
/// <summary>One day (or month) on which the number grew: where it stands, how much came, and the total so far.</summary>
public record GrowthStep(DateOnly Day, double X, decimal Added, decimal Total);
/// <summary>How one number grew inside the dates, drawn as steps (Views/Admin/_DeskGrowth.cshtml). X and Y go from 0 to 100.</summary>
public record Growth(List<GrowthStep> Steps, List<(double X, Words Text)> Days, decimal Top, decimal Gap, bool ByMonth, bool Money)
{
    public double Y(decimal n) => 100 - (double)(n / Top) * 100;
    public Words Say(decimal n) => Money ? Words.Money(n) : new(n.ToString("0"), n.ToString("0"));
}
public record ReportsModel(Period Period, string Show, List<Measure> Measures, Growth Growth, List<Share> Path, List<Share> Outcomes, List<Share> Places, List<Share> Specialties, List<Share> Applications, List<Share> Now);

/// <summary>
/// What the administrator sees of the platform's work: the specialists' team, every session, the money, and the numbers over time.
/// Read from the database; drawn in Razor. No page here reads a child's health record, a session note or a report's text.
/// </summary>
public class AdminPlatformService(ApplicationDbContext db, SpecialistDirectory directory, AdminDeskService desk, PayoutService payouts)
{
    public const int PageSize = 50;
    private static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
    private static bool Has(string? text, string search) => text?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true;
    private static string? Clean(string? search) => string.IsNullOrWhiteSpace(search) ? null : search.Trim();

    // ================= sessions =================

    private static Visit Card(Booking b)
    {
        var data = SpecialistDirectory.ParseObject(b.DataJson);
        var minutes = data["durationMinutes"] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue<int>(out var m) ? m : 60;
        return new(b.ClientId, b.SessionDate.ToDateTime(b.SessionTime), minutes, b.Specialist.ClientId, b.Specialist.User.FullName, new(b.Specialist.Specialty.NameEn, b.Specialist.Specialty.NameAr),
            b.Child.Name, b.UserId, b.User.FullName, b.ConsultationType == "online", b.Price, b.Status, data["declinedAt"] != null, b.Payments.Any(p => p.Status == "paid"), b.Specialist.UserId);
    }

    private IQueryable<Booking> Rows() => db.Bookings.AsNoTracking().AsSplitQuery().Include(b => b.Child).Include(b => b.User).Include(b => b.Payments)
        .Include(b => b.Specialist).ThenInclude(s => s.User).Include(b => b.Specialist).ThenInclude(s => s.Specialty);

    private static bool Matches(Visit v, string? search) => search == null || Has(v.Specialist, search) || Has(v.Parent, search) || Has(v.Child, search) || Has(v.Id, search);

    public async Task<VisitsModel> VisitsAsync(string? view, string? search, bool everything)
    {
        search = Clean(search);
        view = view is "ahead" or "late" or "done" or "off" ? view : "ahead";
        var all = (await Rows().ToListAsync()).Select(Card).ToList();
        bool In(Visit v, string list) => list switch { "late" => v.IsLate, "done" => v.Status == BookingService.Completed, "off" => v.Status == BookingService.Cancelled, _ => v.IsOpen && !v.IsLate };
        var found = all.Where(v => Matches(v, search)).ToList();
        var list = found.Where(v => In(v, view)).OrderByDescending(v => v.Start).ToList();
        if (view == "ahead") list.Reverse();
        var more = !everything && list.Count > PageSize;
        return new(view, search, more ? list.Take(PageSize).ToList() : list, found.Count(v => In(v, "ahead")), found.Count(v => In(v, "late")), found.Count(v => In(v, "done")), found.Count(v => In(v, "off")), more);
    }

    public async Task<VisitRecordModel?> VisitAsync(string? id)
    {
        if (await Rows().Include(b => b.Report).Include(b => b.Review).Include(b => b.Child).ThenInclude(c => c.Family).FirstOrDefaultAsync(b => b.ClientId == id) is not { } b) return null;
        var data = SpecialistDirectory.ParseObject(b.DataJson);
        DateTime? At(string key) => DateTime.TryParse(data[key]?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at) ? Local(at) : null;
        var visit = Card(b);
        var by = b.Status != BookingService.Cancelled ? null : data["cancelledBy"]?.ToString() == "admin" ? new Words("The RAFIQ team", "فريق رفيق") : visit.Declined || data["cancelledBy"]?.ToString() == "specialist" ? new Words("The specialist", "الأخصائي") : new Words("The family", "العائلة");
        return new(visit, Local(b.CreatedAt), by, b.Status == BookingService.Cancelled ? At("cancelledAt") ?? At("declinedAt") : null,
            b.Payments.Where(p => p.Status != "failed").OrderByDescending(p => p.PaidAt).Select(p => Pay(p, visit)).FirstOrDefault(), b.Report is { Status: "submitted" }, b.Review?.Rating,
            FamilyService.FamilyClientId(b.Child.Family), data["cancelledBy"]?.ToString() == "admin" ? data["cancelReason"]?.ToString() : null);
    }

    // ================= money =================

    private static SessionPay Pay(Payment p, Visit v) => new(v, p.Amount, p.Commission, p.CommissionRate * 100, p.SpecialistNet, p.Status, p.PayoutStatus, p.PaidAt is { } at ? Local(at) : null, p.Reference,
        p.Method == null, p.TransferredAt is { } sent ? Local(sent) : null, p.RefundedAt is { } back ? Local(back) : null);

    // The commission of a session and the whole price of a Plus plan are RAFIQ's own; the rest belongs to the specialist.
    private static decimal Mine(Payment p) => p.SubscriptionId != null ? p.Amount : p.Commission;

    private static List<MonthBar> ByMonth(Func<DateOnly, decimal> sum)
    {
        var first = new DateOnly(DateTime.Now.Year, DateTime.Now.Month, 1);
        return Enumerable.Range(0, 6).Select(i => first.AddMonths(i - 5)).Select(m => new MonthBar(m, sum(m))).ToList();
    }
    private static bool Same(DateTime? utc, DateOnly month) => utc is { } t && Local(t) is var l && l.Year == month.Year && l.Month == month.Month;

    public async Task<FinanceModel> FinanceAsync(string? view, string? search, Period period, bool everything)
    {
        search = Clean(search);
                var payments = await db.Payments.AsNoTracking().Where(p => p.Status != "failed").ToListAsync();
        var visits = (await Rows().Where(b => b.Payments.Any()).ToListAsync()).ToDictionary(b => b.BookingId, Card);
        var sessions = payments.Where(p => p.BookingId != null && visits.ContainsKey(p.BookingId.Value)).Select(p => Pay(p, visits[p.BookingId!.Value])).OrderByDescending(p => p.PaidAt).ToList();
        var transfers = await payouts.AdminAsync();

        // Without a chosen list the page opens on what waits, or on the payments when nothing does.
        view = view is "sessions" or "plans" or "todo" ? view : transfers.Open.Count + transfers.Next.Count > 0 || sessions.Any(s => s.RefundDue) ? "todo" : "sessions";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var plans = (await db.Subscriptions.AsNoTracking().AsSplitQuery().Include(s => s.Plan).Include(s => s.Family).ThenInclude(f => f.User).Include(s => s.Payments).Where(s => s.Plan.MonthlyPrice > 0).OrderByDescending(s => s.StartDate).ThenByDescending(s => s.SubscriptionId).ToListAsync())
            .Select(s =>
            {
                var (state, tone) = s.Status != "active" || s.EndDate < today ? (new Words("Ended", "انتهى"), "off") : s.CancelAtPeriodEnd ? (new Words("Will not renew", "لن يتجدد"), "wait") : (new Words("Active", "فعّال"), "ok");
                var last = s.Payments.Where(p => p.Status == "paid").OrderByDescending(p => p.PaidAt).FirstOrDefault();
                return new PlanRow(FamilyService.FamilyClientId(s.Family), s.Family.User.FullName, s.Plan.Name, s.StartDate, s.EndDate, state, tone, s.Payments.Where(p => p.Status == "paid").Sum(p => p.Amount), last?.PaidAt is { } at ? Local(at) : null, last?.Reference);
            }).ToList();

        var kept = payments.Where(p => p.Status == "paid").ToList();
        var inside = kept.Where(p => period.Holds(p.PaidAt is { } at ? Local(at) : (DateTime?)null)).ToList();
        var shownSessions = sessions.Where(s => period.Holds(s.PaidAt)).ToList();
        var shownPlans = plans.Where(p => period.Holds(p.Start)).ToList();
        var (sessionCount, planCount) = (shownSessions.Count, shownPlans.Count);
        if (search != null)
        {
            shownSessions = shownSessions.Where(s => Matches(s.Visit, search) || Has(s.Reference, search)).ToList();
            shownPlans = shownPlans.Where(p => Has(p.Owner, search) || Has(p.Reference, search)).ToList();
        }
        var more = !everything && (view == "sessions" ? shownSessions.Count : view == "plans" ? shownPlans.Count : 0) > PageSize;
        return new(view, search, period, inside.Sum(Mine), inside.Where(p => p.SubscriptionId == null).Sum(p => p.Commission), inside.Where(p => p.SubscriptionId != null).Sum(p => p.Amount), inside.Sum(p => p.Amount),
            sessions.Where(s => s.TransferDue).Sum(s => s.Net), ByMonth(m => kept.Where(p => Same(p.PaidAt, m)).Sum(Mine)), sessions.Where(s => s.RefundDue).OrderBy(s => s.PaidAt).ToList(), transfers,
            more ? shownSessions.Take(PageSize).ToList() : shownSessions, more ? shownPlans.Take(PageSize).ToList() : shownPlans, sessionCount, planCount, await directory.CommissionRateAsync(), more);
    }

    /// <summary>The total so far, day by day. Long periods are counted by month.</summary>
    private static Growth Grow(Period period, IEnumerable<(DateTime At, decimal Much)> events, bool money)
    {
        var inside = events.Where(e => e.Much > 0 && period.Holds(e.At)).Select(e => (Day: DateOnly.FromDateTime(e.At), e.Much)).ToList();
        var to = period.To ?? DateOnly.FromDateTime(DateTime.Now);
        var from = period.From ?? inside.Select(e => e.Day).Append(to.AddDays(-27)).Min();
        if (inside.Count > 0 && inside.Max(e => e.Day) is var last && last > to) to = last;
        var byMonth = to.DayNumber - from.DayNumber > 92;
        if (byMonth) { from = new(from.Year, from.Month, 1); to = new(to.Year, to.Month, 1); }
        double X(DateOnly d) => to == from ? 100 : (d.DayNumber - from.DayNumber) * 100.0 / (to.DayNumber - from.DayNumber);

        var total = 0m;
        var steps = inside.GroupBy(e => byMonth ? new DateOnly(e.Day.Year, e.Day.Month, 1) : e.Day).OrderBy(g => g.Key)
            .Select(g => new GrowthStep(g.Key, X(g.Key), g.Sum(e => e.Much), total += g.Sum(e => e.Much))).ToList();

        // Whole, round numbers beside the lines: never more than five of them.
        var gap = 1m;
        for (var i = 0; total / gap > 4; i++) gap = (i % 3 == 0 ? 2m : i % 3 == 1 ? 5m : 10m) * (decimal)Math.Pow(10, i / 3);
        var top = Math.Max(gap, Math.Ceiling(total / gap) * gap);

        var parts = Math.Min(4, byMonth ? (to.Year - from.Year) * 12 + to.Month - from.Month : to.DayNumber - from.DayNumber);
        var days = Enumerable.Range(0, parts + 1).Select(i => parts == 0 ? to : byMonth ? from.AddMonths(i * ((to.Year - from.Year) * 12 + to.Month - from.Month) / parts) : from.AddDays(i * (to.DayNumber - from.DayNumber) / parts))
            .Select(d => (X(d), Words.Date(d, byMonth ? "MMM yyyy" : "d MMM"))).ToList();
        return new(steps, days, top, gap, byMonth, money);
    }

    /// <summary>RAFIQ's share of the sessions paid from now on. Payments already made keep the share they were made with.</summary>
    public async Task<AdminPeopleService.Result> SetCommissionAsync(ApplicationUser admin, string? value)
    {
        if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) || rate < 0 || rate > 100)
            return AdminPeopleService.Result.Bad("The commission must be between 0 and 100%.", "يجب أن تكون العمولة بين 0 و100%.");
        var text = rate.ToString("0.##", CultureInfo.InvariantCulture);
        var setting = await db.AppSettings.FindAsync("commissionRate");
        if (setting == null) db.AppSettings.Add(setting = new AppSetting { SettingKey = "commissionRate" });
        var old = setting.Value ?? "10";
        setting.Value = text;
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedByUserId = admin.Id;
        if (old != text) db.AdminActions.Add(new AdminAction { ActionType = "commission-changed", Reason = $"{old}% -> {text}%", UserId = admin.Id });
        await db.SaveChangesAsync();
        return AdminPeopleService.Result.Done($"The commission is {text}% for sessions paid from now on.", $"صارت العمولة {text}% للجلسات التي تُدفع من الآن.");
    }

    // ================= the specialists' team =================

    private async Task<List<TeamRow>> TeamRowsAsync(string? id = null)
    {
        var list = await directory.Query().AsNoTracking().Where(s => id == null ? s.VerificationStatus == "approved" || s.VerificationStatus == "suspended" : s.ClientId == id).ToListAsync();
        var ids = list.Select(s => s.SpecialistId).ToList();
        var today = DateOnly.FromDateTime(DateTime.Now);
        var held = await db.Bookings.Where(b => ids.Contains(b.SpecialistId) && b.Status == BookingService.Completed).GroupBy(b => b.SpecialistId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.N);
        var ahead = await db.Bookings.Where(b => ids.Contains(b.SpecialistId) && b.SessionDate >= today && b.Status != BookingService.Completed && b.Status != BookingService.Cancelled).GroupBy(b => b.SpecialistId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.N);
        var stars = await db.Reviews.Where(r => ids.Contains(r.Booking.SpecialistId)).GroupBy(r => r.Booking.SpecialistId).Select(g => new { g.Key, N = g.Count(), Avg = g.Average(r => (double)r.Rating) }).ToDictionaryAsync(g => g.Key, g => (g.N, g.Avg));
        return list.OrderBy(s => s.User.FullName).Select(s => new TeamRow(s.ClientId, s.UserId, s.User.FullName, s.User.Email ?? "", new(s.Specialty.NameEn, s.Specialty.NameAr), s.SessionFee,
            held.GetValueOrDefault(s.SpecialistId), ahead.GetValueOrDefault(s.SpecialistId), stars.TryGetValue(s.SpecialistId, out var r) ? r.Avg : null, r.N, s.VerificationStatus == "approved", s.User.Status != "inactive")).ToList();
    }

    public async Task<TeamModel> TeamAsync(string? view, string? search)
    {
        search = Clean(search);
        var all = await TeamRowsAsync();
        view = view == "suspended" ? view : "working";
        var list = all.Where(s => s.Working == (view == "working") && (search == null || Has(s.Name, search) || Has(s.Email, search) || Has(s.Specialty.English, search) || Has(s.Specialty.Arabic, search))).ToList();
        return new(view, search, list, all.Count(s => s.Working), all.Count(s => !s.Working), await db.Specialists.CountAsync(s => s.VerificationStatus == "pending"));
    }

    public async Task<TeamMemberModel?> TeamMemberAsync(string? id)
    {
        if (string.IsNullOrEmpty(id) || await directory.Query().AsNoTracking().FirstOrDefaultAsync(s => s.ClientId == id && (s.VerificationStatus == "approved" || s.VerificationStatus == "suspended")) is not { } s) return null;
        return new((await TeamRowsAsync(id))[0], desk.Details(s), s.VerificationStatus == "suspended" ? SpecialistDirectory.ParseObject(s.ReviewJson)["suspensionReason"]?.ToString() : null,
            await db.SpecialistPosts.AsNoTracking().Where(p => p.SpecialistId == s.SpecialistId).OrderByDescending(p => p.CreatedAt).ToListAsync(), SpecialistLookService.Read(s).CoverFile != null);
    }

    // ================= numbers over time =================

    public async Task<ReportsModel> ReportsAsync(Period period, string? show = null)
    {
        var staff = await (from r in db.UserRoles join role in db.Roles on r.RoleId equals role.Id where role.Name == AppRoles.Admin select r.UserId).ToListAsync();
        var people = (await db.Users.AsNoTracking().Select(u => new { u.Id, u.CreatedAt, Specialist = u.Specialist != null }).ToListAsync()).Where(u => !staff.Contains(u.Id)).Select(u => (At: Local(u.CreatedAt), u.Specialist)).ToList();
        var specialists = (await db.Specialists.AsNoTracking().Select(s => new { s.CreatedAt, s.VerificationStatus }).ToListAsync()).Select(s => (At: Local(s.CreatedAt), Status: s.VerificationStatus)).ToList();
        var visits = (await Rows().ToListAsync()).Select(Card).ToList();
        var reports = (await db.Reports.AsNoTracking().Where(r => r.Status == "submitted" && r.SubmittedAt != null).Select(r => r.SubmittedAt!.Value).ToListAsync()).Select(Local).ToList();
        var paid = (await db.Payments.AsNoTracking().Where(p => p.Status == "paid" && p.PaidAt != null).ToListAsync()).ToList();
        var held = visits.Where(v => v.Status == BookingService.Completed).ToList();

        var before = period.Before;
        Measure Of(string key, Words name, Func<Period, decimal> count, bool money = false)
        {
            Words Say(decimal n) => money ? Words.Money(n) : new(n.ToString("0"), n.ToString("0"));
            var now = count(period);
            var was = before == null ? (decimal?)null : count(before);
            return new(key, name, Say(now), was is { } w ? Say(w) : null, was is { } x ? now.CompareTo(x) : 0);
        }
        var inside = visits.Where(v => period.Holds(v.Start)).ToList();
        var heldInside = inside.Where(v => v.Status == BookingService.Completed).ToList();
        var joined = specialists.Where(s => period.Holds(s.At)).ToList();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        show = show is "held" or "income" or "applications" or "reports" ? show : "accounts";
        IEnumerable<(DateTime At, decimal Much)> events = show switch
        {
            "held" => held.Select(v => (v.Start, 1m)),
            "income" => paid.Select(p => (Local(p.PaidAt!.Value), Mine(p))),
            "applications" => specialists.Select(s => (s.At, 1m)),
            "reports" => reports.Select(at => (at, 1m)),
            _ => people.Select(u => (u.At, 1m))
        };
        // From joining to the first session: families, each step inside the one before.
        var withChild = await db.Children.Where(c => c.ArchivedAt == null).Select(c => c.FamilyId).Distinct().CountAsync();
        var asked = await db.Bookings.Select(b => b.Child.FamilyId).Distinct().CountAsync();
        var met = await db.Bookings.Where(b => b.Status == BookingService.Completed).Select(b => b.Child.FamilyId).Distinct().CountAsync();
        var families = await db.Families.CountAsync();

        return new(period, show,
        [
            Of("accounts", new("New accounts", "حسابات جديدة"), p => people.Count(u => p.Holds(u.At))),
            Of("held", new("Sessions held", "جلسات تمّت"), p => held.Count(v => p.Holds(v.Start))),
            Of("income", new("RAFIQ's income", "دخل رفيق"), p => paid.Where(x => p.Holds(Local(x.PaidAt!.Value))).Sum(Mine), true),
            Of("applications", new("Specialist applications", "طلبات أخصائيين"), p => specialists.Count(s => p.Holds(s.At))),
            Of("reports", new("Reports sent to families", "تقارير وصلت العائلات"), p => reports.Count(r => p.Holds(r)))
        ],
            Grow(period, events, show == "income"),
            [
                new(new("Joined RAFIQ", "انضمت إلى رفيق"), families), new(new("Added a child", "أضافت طفلها"), withChild),
                new(new("Asked for a session", "طلبت جلسة"), asked), new(new("Met a specialist", "قابلت أخصائيًا"), met)
            ],
            [
                new(new("Finished", "انتهت"), heldInside.Count), new(new("Confirmed", "مؤكدة"), inside.Count(v => v.IsOpen && !v.IsLate && v.Paid)),
                new(new("Waiting for an answer or payment", "بانتظار رد أو دفع"), inside.Count(v => v.IsOpen && !v.IsLate && !v.Paid)),
                new(new("Time passed, not finished", "مضى وقتها ولم تُنهَ"), inside.Count(v => v.IsLate)), new(new("Cancelled or declined", "أُلغيت أو اعتُذر عنها"), inside.Count(v => v.Status == BookingService.Cancelled))
            ],
            [new(new("Online", "عن بُعد"), heldInside.Count(v => v.Online)), new(new("In person", "حضوري"), heldInside.Count(v => !v.Online))],
            heldInside.GroupBy(v => v.Specialty).Select(g => new Share(g.Key, g.Count())).OrderByDescending(s => s.Count).Take(6).ToList(),
            [
                new(new("Approved", "معتمد"), joined.Count(s => s.Status == "approved")), new(new("Waiting for review", "بانتظار المراجعة"), joined.Count(s => s.Status == "pending")),
                new(new("Changes requested", "طُلب تعديل"), joined.Count(s => s.Status == "needs_changes")), new(new("Rejected", "مرفوض"), joined.Count(s => s.Status == "rejected")), new(new("Suspended", "موقوف"), joined.Count(s => s.Status == "suspended"))
            ],
            [
                new(new("Approved specialists", "أخصائيون معتمدون"), specialists.Count(s => s.Status == "approved")), new(new("Families", "عائلات"), families),
                new(new("Children", "أطفال"), await db.Children.CountAsync(c => c.ArchivedAt == null)),
                new(new("Families on Plus", "عائلات على Plus"), await db.Subscriptions.Where(s => s.Status == "active" && s.Plan.MonthlyPrice > 0 && (s.EndDate == null || s.EndDate >= today)).Select(s => s.FamilyId).Distinct().CountAsync()),
                new(new("Topics Rafiq knows", "مواضيع يعرفها رفيق"), await db.AiKnowledgeEntries.CountAsync(k => k.IsActive))
            ]);
    }
}
