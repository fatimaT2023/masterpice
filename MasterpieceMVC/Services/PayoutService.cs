using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

public record StatementLine(string BookingId, DateOnly Date, string Child, decimal Net);

/// <summary>One monthly statement, as the administrator and the specialist see it.</summary>
public record StatementCard(string Id, string SpecialistId, string Name, DateOnly Month, decimal Amount, decimal Dollars, string? PayPalEmail, string? Answer, string Status,
    string? Method, string? Detail, string? Reference, DateTime? SentAt, DateTime? PaidAt, List<StatementLine> Lines)
{
    public Words MonthName => Words.Date(Month, "MMMM yyyy");
    public bool Open => Status is "ready" or "failed";
    public bool CanSend => Open && Answer != "question" && PayPalEmail != null;
    public (Words Text, string Tone) State => Status switch
    {
        "paid" => (new("Transferred", "حُوّل"), "ok"),
        "sending" => Detail == "UNCLAIMED" ? (new("Nobody has accepted it in PayPal", "لم يستلمه أحد في PayPal"), "act") : (new("On its way", "في الطريق"), "wait"),
        _ when Answer == "question" => (new("The specialist has a question", "للأخصائي ملاحظة"), "act"),
        "failed" => (new("Did not go through", "لم يتم التحويل"), "act"),
        _ when Answer == "approved" => (new("Approved", "وافق الأخصائي"), "ok"),
        _ => (new("Waiting for approval", "بانتظار موافقة الأخصائي"), "wait")
    };
    /// <summary>PayPal has no account with this email, so the money waits there.</summary>
    public bool Unclaimed => Status == "sending" && Detail == "UNCLAIMED";
    /// <summary>Why PayPal did not send it, in plain words.</summary>
    public Words? Why => Status != "failed" ? null : Detail switch
    {
        "RECEIVER_ACCOUNT_INVALID" or "RECEIVER_ACCOUNT_LOCKED" or "RECEIVER_UNCONFIRMED" or "RECEIVER_UNREGISTERED" => new("PayPal could not deliver to this email. The specialist should check it.", "لم يستطع PayPal التسليم إلى هذا البريد. على الأخصائي مراجعته."),
        "RETURNED" => new("The money came back. Send it again when the specialist's PayPal email is right.", "رجع المبلغ. أرسله مرة أخرى بعد أن يصحّح الأخصائي بريد PayPal."),
        "INSUFFICIENT_FUNDS" => new("There is not enough money in RAFIQ's PayPal account.", "لا يوجد رصيد كافٍ في حساب PayPal الخاص برفيق."),
        "AUTHORIZATION_ERROR" or "NOT_AUTHORIZED" or "PERMISSION_DENIED" or "HTTP_403" => new("RAFIQ's PayPal app may not send transfers yet. Turn on Payouts in its settings at PayPal.", "تطبيق رفيق في PayPal غير مسموح له بالتحويل بعد. فعّل Payouts من إعداداته في PayPal."),
        "NO_ACCESS" => new("PayPal could not be opened with the site's keys. Nothing was sent.", "لم يفتح PayPal بمفاتيح الموقع. لم يُرسل شيء."),
        _ => new($"PayPal refused it ({Detail}). Nothing was sent.", $"رفضه PayPal ({Detail}). لم يُرسل شيء.")
    };
}

/// <param name="Next">Finished sessions that will be in the next statement.</param>
public record PayoutsModel(List<StatementCard> Open, List<StatementCard> Paid, List<(string Name, int Count, decimal Sum)> Next, bool PayPal)
{
    public List<StatementCard> Ready => Open.Where(s => s.CanSend && s.Status == "ready").ToList();
    public int Todo => Open.Count(s => s.Open);
}

/// <summary>
/// The monthly transfer to specialists. At the start of a month the finished sessions of the month before become one statement for each specialist;
/// the specialist approves it or asks about it, and the administrator sends it with PayPal (sandbox) from the finance page.
/// </summary>
public class PayoutService(ApplicationDbContext db, PayPalService paypal, IConfiguration config, EmailService email, ILogger<PayoutService> logger)
{
    /// <summary>Said in every place that speaks of transfers.</summary>
    public static readonly Words Rule = new("Transfers are monthly, in the first five days of the next month.", "التحويل شهري، خلال أول خمسة أيام من الشهر التالي.");

    // Statements are made, and lost answers asked again, by one at a time.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public record Result(bool Ok, Words Text);
    private static Result Yes(string en, string ar) => new(true, new(en, ar));
    private static Result No(string en, string ar) => new(false, new(en, ar));
    private static DateOnly ThisMonth => new(DateTime.Now.Year, DateTime.Now.Month, 1);
    private static DateTime? Local(DateTime? utc) => utc is { } t ? DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime() : null;

    private IQueryable<Payment> Unsettled() => db.Payments.Where(p => p.BookingId != null && p.PayoutStatementId == null && p.Status == "paid" && p.PayoutStatus == "pending" && p.Booking!.Status == BookingService.Completed);
    private IQueryable<PayoutStatement> Full() => db.PayoutStatements.Include(s => s.Specialist).ThenInclude(s => s.User).Include(s => s.Payments).ThenInclude(p => p.Booking!).ThenInclude(b => b.Child);

    private StatementCard Card(PayoutStatement s) => new(s.ClientId, s.Specialist.ClientId, s.Specialist.User.FullName, s.Month, s.Amount, s.Dollars ?? PayPalService.ToDollars(s.Amount, config),
        s.Status is "sending" or "paid" ? s.SentTo : s.Specialist.PayPalEmail, s.Answer, s.Status, s.Method, s.Detail, s.Reference, Local(s.SentAt), Local(s.PaidAt),
        s.Payments.OrderBy(p => p.Booking!.SessionDate).ThenBy(p => p.Booking!.SessionTime).Select(p => new StatementLine(p.Booking!.ClientId, p.Booking.SessionDate, p.Booking.Child.Name, p.SpecialistNet)).ToList());

    // ---------- making the statements ----------

    /// <summary>Makes the statements of the month that ended. With early, of this month up to now. A specialist gets one for each month.</summary>
    public async Task<int> PrepareAsync(bool early = false, CancellationToken ct = default)
    {
        var month = early ? ThisMonth : ThisMonth.AddMonths(-1);
        var made = new List<PayoutStatement>();
        await Gate.WaitAsync(ct);
        try
        {
            var first = ThisMonth;
            var waiting = await Unsettled().Where(p => early || p.Booking!.SessionDate < first).Include(p => p.Booking!).ThenInclude(b => b.Specialist).ThenInclude(s => s.User).ToListAsync(ct);
            if (waiting.Count == 0) return 0;
            var have = await db.PayoutStatements.Where(s => s.Month == month).Select(s => s.SpecialistId).ToListAsync(ct);
            foreach (var group in waiting.GroupBy(p => p.Booking!.SpecialistId).Where(g => !have.Contains(g.Key)))
            {
                var statement = new PayoutStatement { ClientId = Guid.NewGuid().ToString("N"), Month = month, SpecialistId = group.Key, Specialist = group.First().Booking!.Specialist, Amount = group.Sum(p => p.SpecialistNet) };
                foreach (var p in group) p.PayoutStatement = statement;
                db.PayoutStatements.Add(statement);
                made.Add(statement);
            }
            await db.SaveChangesAsync(ct);
        }
        finally { Gate.Release(); }

        foreach (var s in made)
        {
            var name = Words.Date(s.Month, "MMMM yyyy");
            email.Queue(s.Specialist.User.Email, $"كشف {name.Arabic} جاهز · Your {name.English} statement is ready",
                "جهّزنا كشف جلساتك لهذا الشهر. راجعه ثم وافق عليه، أو اكتب لنا إن كانت لديك ملاحظة.", "We put your sessions of the month together. Check the statement and approve it, or write to us if something is not right.",
                "افتح الكشف", "Open the statement", "/Specialist/Earnings", Rule, false,
                (new("Sessions", "الجلسات"), Words.Sessions(s.Payments.Count)), (new("For you", "لك"), Words.Money(s.Amount)));
        }
        return made.Count;
    }

    // ---------- the finance page ----------

    public async Task<PayoutsModel> AdminAsync()
    {
        var open = await Full().AsNoTracking().AsSplitQuery().Where(s => s.Status != "paid").OrderBy(s => s.Month).ThenBy(s => s.PayoutStatementId).ToListAsync();
        var paid = await Full().AsNoTracking().AsSplitQuery().Where(s => s.Status == "paid").OrderByDescending(s => s.PaidAt).Take(12).ToListAsync();
        var next = await Unsettled().Select(p => new { p.Booking!.SpecialistId, p.Booking.Specialist.User.FullName, p.SpecialistNet }).ToListAsync();
        return new(open.Select(Card).ToList(), paid.Select(Card).ToList(), next.GroupBy(p => p.SpecialistId).Select(g => (g.First().FullName, g.Count(), g.Sum(p => p.SpecialistNet))).OrderBy(g => g.FullName).ToList(), PayPalService.IsReady(config));
    }

    /// <summary>Sends one statement with PayPal.</summary>
    public async Task<Result> SendAsync(ApplicationUser admin, string? id, CancellationToken ct = default)
    {
        if (!PayPalService.IsReady(config)) return No("PayPal is not set up on this site.", "PayPal غير مُعدّ في هذا الموقع.");
        if (await db.PayoutStatements.AsNoTracking().Include(s => s.Specialist).Include(s => s.Payments).ThenInclude(p => p.Booking).FirstOrDefaultAsync(s => s.ClientId == id, ct) is not { } s) return No("This statement no longer exists.", "هذا الكشف لم يعد موجودًا.");
        if (s.Specialist.PayPalEmail is not { } to) return No("The specialist has not added a PayPal email yet.", "لم يضف الأخصائي بريد PayPal بعد.");
        if (s.Answer == "question") return No("The specialist has a question about this statement. Answer it first.", "للأخصائي ملاحظة على هذا الكشف. أجب عنها أولًا.");
        if (s.Payments.Count == 0 || s.Payments.Any(p => p.Status != "paid" || p.PayoutStatus != "pending") || s.Payments.Sum(p => p.SpecialistNet) != s.Amount) return No("The sessions of this statement changed. Nothing was sent.", "تغيّرت جلسات هذا الكشف. لم يُرسل شيء.");

        // Taken in one step, so two clicks or two administrators cannot send it twice.
        var (now, dollars) = (DateTime.UtcNow, PayPalService.ToDollars(s.Amount, config));
        var mine = await db.PayoutStatements.Where(x => x.PayoutStatementId == s.PayoutStatementId && (x.Status == "ready" || x.Status == "failed") && (x.Answer == null || x.Answer != "question"))
            .ExecuteUpdateAsync(x => x.SetProperty(p => p.Status, "sending").SetProperty(p => p.Method, "paypal").SetProperty(p => p.Dollars, dollars).SetProperty(p => p.SentTo, to).SetProperty(p => p.Attempt, p => p.Attempt + 1)
                .SetProperty(p => p.BatchId, (string?)null).SetProperty(p => p.Detail, (string?)null).SetProperty(p => p.SentAt, now).SetProperty(p => p.UserId, admin.Id), ct);
        if (mine == 0) return No("This transfer was already sent, or it changed. Check the list.", "أُرسل هذا التحويل من قبل أو تغيّر. راجع القائمة.");

        // The rest must finish even if the administrator closes the page.
        for (var look = 0; look < 4; look++)
        {
            if (look > 0) await Task.Delay(1200, CancellationToken.None);
            await FollowAsync(s.PayoutStatementId);
            if (await db.PayoutStatements.Where(x => x.PayoutStatementId == s.PayoutStatementId).Select(x => new { x.Status, x.BatchId, x.Detail }).FirstAsync(CancellationToken.None) is var after && (after.Status != "sending" || after.BatchId == null || after.Detail == "UNCLAIMED")) break;
        }
        var card = Card(await Full().AsNoTracking().FirstAsync(x => x.PayoutStatementId == s.PayoutStatementId, CancellationToken.None));
        var (money, name) = ("$" + dollars.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), card.Name);
        return card.Status switch
        {
            "paid" => Yes($"{money} arrived in {name}'s PayPal.", $"وصل {money} إلى PayPal الخاص بـ {name}."),
            "failed" => new(false, card.Why!),
            _ when card.Detail == "UNCLAIMED" => No($"{money} left, but PayPal has no account with this email. The card says what to do.", $"خرج {money}، لكن لا يوجد حساب PayPal بهذا البريد. البطاقة توضح ما العمل."),
            _ => Yes($"{money} is on its way to {name}. The page shows when it arrives.", $"{money} في الطريق إلى {name}. ستُظهر الصفحة وصوله.")
        };
    }

    /// <summary>Sends every statement that is ready. One that fails does not stop the others.</summary>
    public async Task<Result> SendAllAsync(ApplicationUser admin)
    {
        var ready = (await AdminAsync()).Ready;
        if (ready.Count == 0) return No("Nothing is ready to send.", "لا شيء جاهز للإرسال.");
        var sent = 0;
        foreach (var s in ready) if ((await SendAsync(admin, s.Id)).Ok) sent++;
        return sent == ready.Count ? Yes($"All {sent} transfers were sent.", $"أُرسلت كل التحويلات ({sent}).") : No($"{sent} of {ready.Count} were sent. The others say why below.", $"أُرسل {sent} من {ready.Count}. سبب الباقي مكتوب في الأسفل.");
    }

    /// <summary>The administrator sent this month another way, for a specialist without PayPal.</summary>
    public async Task<Result> RecordAsync(ApplicationUser admin, string? id)
    {
        var now = DateTime.UtcNow;
        var mine = await db.PayoutStatements.Where(x => x.ClientId == id && (x.Status == "ready" || x.Status == "failed") && (x.Answer == null || x.Answer != "question"))
            .ExecuteUpdateAsync(x => x.SetProperty(p => p.Status, "sending").SetProperty(p => p.Method, "outside").SetProperty(p => p.Dollars, (decimal?)null).SetProperty(p => p.SentTo, (string?)null).SetProperty(p => p.Detail, (string?)null).SetProperty(p => p.SentAt, now).SetProperty(p => p.UserId, admin.Id));
        if (mine == 0) return No("This was already recorded, or it changed. Check the list.", "سُجّل هذا من قبل أو تغيّر. راجع القائمة.");
        await ArrivedAsync(await db.PayoutStatements.Where(x => x.ClientId == id).Select(x => x.PayoutStatementId).FirstAsync(), null);
        return Yes("The transfer is recorded. The specialist sees it in Earnings.", "سُجّل التحويل. يراه الأخصائي في صفحة الأرباح.");
    }

    /// <summary>The question was settled in the messages: the statement can be sent again.</summary>
    public async Task<Result> SettleQuestionAsync(string? id) =>
        await db.PayoutStatements.Where(x => x.ClientId == id && x.Answer == "question" && (x.Status == "ready" || x.Status == "failed")).ExecuteUpdateAsync(x => x.SetProperty(p => p.Answer, (string?)null).SetProperty(p => p.AnsweredAt, (DateTime?)null)) == 0
            ? No("This statement changed. Check the list.", "تغيّر هذا الكشف. راجع القائمة.") : Yes("The question is closed. The specialist can approve the statement now.", "أُغلقت الملاحظة. يمكن للأخصائي الموافقة على الكشف الآن.");

    // ---------- following a transfer ----------

    /// <summary>Asks PayPal about every transfer that has not arrived. Returns how many arrived now.</summary>
    public async Task<int> FollowAllAsync()
    {
        if (!PayPalService.IsReady(config)) return 0;
        var going = await db.PayoutStatements.Where(s => s.Status == "sending" && s.Method == "paypal").Select(s => s.PayoutStatementId).ToListAsync();
        foreach (var id in going) await FollowAsync(id);
        return await db.PayoutStatements.CountAsync(s => going.Contains(s.PayoutStatementId) && s.Status == "paid");
    }

    /// <summary>Takes back a transfer nobody accepted, so it can be sent to another email.</summary>
    public async Task<Result> TakeBackAsync(string? id)
    {
        if (await db.PayoutStatements.AsNoTracking().FirstOrDefaultAsync(s => s.ClientId == id && s.Status == "sending" && s.Method == "paypal" && s.BatchId != null) is not { } s) return No("This transfer changed. Check the list.", "تغيّر هذا التحويل. راجع القائمة.");
        try
        {
            if (await paypal.PayoutAsync(s.BatchId!, CancellationToken.None) is { Status: "sending", Detail: "UNCLAIMED", Item: { } item }) await paypal.TakeBackAsync(item, CancellationToken.None);
        }
        catch (PayPalService.PayPalException ex) { logger.LogWarning("Transfer {Id} was not taken back: {Name} {Why}", s.PayoutStatementId, ex.Name, ex.Message); }
        // Only what PayPal says now counts: returned, or accepted at the last moment.
        await FollowAsync(s.PayoutStatementId);
        return await db.PayoutStatements.Where(x => x.PayoutStatementId == s.PayoutStatementId).Select(x => x.Status).FirstAsync() switch
        {
            "failed" => Yes("The money came back to RAFIQ. It can be sent again.", "رجع المبلغ إلى رفيق. يمكن إرساله من جديد."),
            "paid" => No("It was accepted in the meantime, so it did not come back.", "استُلم المبلغ في هذه الأثناء، فلم يرجع."),
            _ => No("PayPal did not return it yet. Try again in a moment.", "لم يُرجعه PayPal بعد. حاول بعد لحظات.")
        };
    }

    private async Task FollowAsync(int id)
    {
        await Gate.WaitAsync();
        try
        {
            var s = await db.PayoutStatements.AsNoTracking().FirstOrDefaultAsync(x => x.PayoutStatementId == id && x.Status == "sending" && x.Method == "paypal");
            if (s == null) return;
            PayPalService.Payout now;
            if (s.BatchId == null)
            {
                // First time, or the answer was lost: the same number again, which PayPal never pays twice.
                now = await paypal.PayOutAsync($"RAFIQ-{s.ClientId}-{s.Attempt}", s.SentTo!, s.Dollars!.Value, "Your monthly transfer from Rafiq", $"Your sessions of {Words.Date(s.Month, "MMMM yyyy").English} with Rafiq", CancellationToken.None);
                await db.PayoutStatements.Where(x => x.PayoutStatementId == id && x.Status == "sending").ExecuteUpdateAsync(x => x.SetProperty(p => p.BatchId, now.BatchId));
            }
            now = await paypal.PayoutAsync(s.BatchId ?? (await db.PayoutStatements.Where(x => x.PayoutStatementId == id).Select(x => x.BatchId).FirstAsync())!, CancellationToken.None);
            if (now.Status == "paid") await ArrivedAsync(id, now.Reference ?? now.BatchId);
            else await db.PayoutStatements.Where(x => x.PayoutStatementId == id && x.Status == "sending").ExecuteUpdateAsync(x => x.SetProperty(p => p.Status, now.Status).SetProperty(p => p.Detail, now.Detail));
        }
        catch (PayPalService.PayPalException ex)
        {
            // A clear no before PayPal gave a number means nothing was sent. Anything else is asked again later.
            if (ex.Refused) await db.PayoutStatements.Where(x => x.PayoutStatementId == id && x.Status == "sending" && x.BatchId == null).ExecuteUpdateAsync(x => x.SetProperty(p => p.Status, "failed").SetProperty(p => p.Detail, ex.Name));
            logger.LogWarning("Transfer {Id}: {Why}", id, ex.Message);
        }
        finally { Gate.Release(); }
    }

    // The money arrived: the statement, its sessions and the log change together.
    private async Task ArrivedAsync(int id, string? reference)
    {
        var now = DateTime.UtcNow;
        await using var change = await db.Database.BeginTransactionAsync();
        if (await db.PayoutStatements.Where(x => x.PayoutStatementId == id && x.Status == "sending").ExecuteUpdateAsync(x => x.SetProperty(p => p.Status, "paid").SetProperty(p => p.PaidAt, now).SetProperty(p => p.Reference, reference).SetProperty(p => p.Detail, (string?)null)) == 0) return;
        await db.Payments.Where(p => p.PayoutStatementId == id).ExecuteUpdateAsync(p => p.SetProperty(x => x.PayoutStatus, "transferred").SetProperty(x => x.TransferredAt, now));
        var s = await db.PayoutStatements.AsNoTracking().Include(x => x.Specialist).ThenInclude(x => x.User).FirstAsync(x => x.PayoutStatementId == id);
        db.AdminActions.Add(new AdminAction { UserId = s.UserId!, TargetUserId = s.Specialist.UserId, SpecialistId = s.SpecialistId, ActionType = "payout-transferred", Reason = s.ClientId, CreatedAt = now });
        await db.SaveChangesAsync();
        await change.CommitAsync();

        var facts = new List<(Words, Words)> { (new("Month", "الشهر"), Words.Date(s.Month, "MMMM yyyy")), (new("Amount", "المبلغ"), Words.Money(s.Amount)) };
        if (s.Method == "paypal") facts.Add((new("In PayPal", "في PayPal"), new($"${s.Dollars:0.00}", $"${s.Dollars:0.00}")));
        email.Queue(s.Specialist.User.Email, "وصل تحويلك الشهري · Your monthly transfer was sent", "حوّل لك فريق رفيق أرباح جلساتك. شكرًا على وقوفك مع العائلات.", "The RAFIQ team transferred what your sessions earned. Thank you for standing with the families.",
            "افتح الأرباح", "Open earnings", "/Specialist/Earnings", null, false, [.. facts]);
    }

    // ---------- the specialist ----------

    public async Task<List<StatementCard>> MineAsync(int specialistId) =>
        (await Full().AsNoTracking().AsSplitQuery().Where(s => s.SpecialistId == specialistId).OrderByDescending(s => s.Month).ToListAsync()).Select(Card).ToList();

    public Task<int> ToAnswerAsync(string userId) => db.PayoutStatements.CountAsync(s => s.Specialist.UserId == userId && s.Status == "ready" && s.Answer == null);

    public async Task<Result> ApproveAsync(Specialist me, string? id)
    {
        var now = DateTime.UtcNow;
        return await db.PayoutStatements.Where(s => s.ClientId == id && s.SpecialistId == me.SpecialistId && (s.Status == "ready" || s.Status == "failed")).ExecuteUpdateAsync(s => s.SetProperty(x => x.Answer, "approved").SetProperty(x => x.AnsweredAt, now)) == 0
            ? No("This statement was already sent, or it no longer exists.", "أُرسل هذا الكشف من قبل أو لم يعد موجودًا.")
            : me.PayPalEmail == null ? Yes("Approved. Add your PayPal email so the money can reach you.", "تمت الموافقة. أضف بريد PayPal ليصلك المبلغ.") : Yes("Approved. The transfer comes in its time.", "تمت الموافقة. سيصلك التحويل في موعده.");
    }

    /// <summary>Changes where the money goes, and tells the specialist's own email about it.</summary>
    public async Task<Result> SaveEmailAsync(Specialist me, string? address)
    {
        address = address?.Trim().ToLowerInvariant();
        if (address is not { Length: >= 5 and <= 127 } || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(address) || address.Any(char.IsWhiteSpace)) return No("Write the email of your PayPal account.", "اكتب بريد حسابك في PayPal.");
        if (address == me.PayPalEmail) return Yes("This is already your PayPal email.", "هذا هو بريدك في PayPal من قبل.");
        await db.Specialists.Where(s => s.SpecialistId == me.SpecialistId).ExecuteUpdateAsync(s => s.SetProperty(x => x.PayPalEmail, address));
        email.Queue(me.User.Email, "تغيّر بريد التحويلات · Your transfer email changed", "ستصل تحويلاتك الشهرية إلى البريد التالي في PayPal.", "Your monthly transfers will go to the PayPal email below.",
            "افتح الأرباح", "Open earnings", "/Specialist/Earnings", new("If you did not change it, change your password and write to us.", "إن لم تغيّره أنت، غيّر كلمة السر واكتب لنا."), false, (new("PayPal email", "بريد PayPal"), new(address, address)));
        return Yes("Saved. Your next transfers go to this PayPal email.", "حُفظ. تصل تحويلاتك القادمة إلى هذا البريد في PayPal.");
    }
}

/// <summary>Works beside the site: makes the statements when a month ends, and follows transfers until they arrive.</summary>
public class PayoutClock(IServiceScopeFactory scopes, IConfiguration config, ILogger<PayoutClock> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (!config.GetValue("Payouts:Automatic", true)) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10));
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stop);
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var payouts = scope.ServiceProvider.GetRequiredService<PayoutService>();
                    var made = await payouts.PrepareAsync(ct: stop);
                    if (made > 0) logger.LogInformation("{Count} monthly statements made.", made);
                    await payouts.FollowAllAsync();
                }
                catch (Exception e) when (e is not OperationCanceledException) { logger.LogWarning(e, "The monthly transfers could not be looked at. The next try is in ten minutes."); }
            }
            while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException) { /* The site is closing. */ }
    }
}
