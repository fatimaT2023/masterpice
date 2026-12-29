using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// Paying through CliQ (JoPACC sandbox), in two steps:
//   1. StartAsync:   the server decides the amount from the database and sends the payment request to JoPACC.
//   2. ConfirmAsync: the server asks JoPACC for the status. Only when it is Accepted, with the same amount
//                    and our own reference, does it record the Payment and start the plan or confirm the session.
// The browser never sends an amount and never talks to JoPACC.
//
// Paying through PayPal (sandbox) records the payment in the same way:
//   1. StartPayPalAsync:  the server creates the order in dollars, and the family is sent to PayPal to approve it.
//   2. FinishPayPalAsync: back on the site, the server takes the money and records it only when PayPal says it is
//                         completed, with the same amount and our own reference.
public class CheckoutService(
    ApplicationDbContext db,
    FamilyService families,
    BookingService bookings,
    JoPaccService jopacc,
    PayPalService paypal,
    IConfiguration config,
    ILogger<CheckoutService> logger)
{
    public const string Subscription = "subscription", Session = "session", Method = "cliq", PayPal = "paypal";
    private const int AttemptsPerHour = 10;

    public record Outcome(int Status, string? Error, PaymentAttempt? Attempt = null, Payment? Payment = null)
    {
        public static Outcome Bad(string message) => new(400, message);
        public static readonly Outcome Forbidden = new(403, "Not allowed.");
        public static Outcome Gateway(string message) => new(502, message);
    }

    public string EnvironmentName => jopacc.EnvironmentName;

    // What is being paid for, checked and priced from the database. Error is set when it cannot be paid.
    private async Task<(Outcome? Error, PaymentAttempt Attempt, string Note)> PrepareAsync(ApplicationUser me, string? kind, string? target, string method, CancellationToken ct)
    {
        var attempt = new PaymentAttempt
        {
            Kind = kind ?? "", UserId = me.Id, Status = "initiated", CreatedAt = DateTime.UtcNow, Method = method,
            EndToEnd = "RAFIQ-" + Guid.NewGuid().ToString("N")
        };
        var since = DateTime.UtcNow.AddHours(-1);
        if (await db.PaymentAttempts.CountAsync(a => a.UserId == me.Id && a.CreatedAt > since, ct) >= AttemptsPerHour)
            return (Outcome.Bad("Too many payment attempts. Please wait a little and try again."), attempt, "");
        string note;
        if (kind == Subscription)
        {
            var family = await families.FindFamilyByClientIdAsync(target);
            var error = await CheckSubscriptionAsync(me, family);
            if (error != null) return (error, attempt, "");
            var plus = await db.Plans.FirstAsync(p => p.Name == "Plus", ct);
            attempt.FamilyId = family!.FamilyId;
            attempt.Amount = PayPalService.ToDinars(plus.MonthlyPrice, config);
            attempt.Currency = "JOD";
            note = "RAFIQ Plus monthly plan";
        }
        else if (kind == Session)
        {
            var booking = await bookings.Query().FirstOrDefaultAsync(b => b.ClientId == target, ct);
            var error = await CheckSessionAsync(me, booking);
            if (error != null) return (error, attempt, "");
            attempt.BookingId = booking!.BookingId;
            attempt.Amount = booking.Price;
            attempt.Currency = booking.Specialist.Currency;
            note = "RAFIQ session " + booking.ClientId;
        }
        else return (Outcome.Bad("Choose what you are paying for."), attempt, "");

        return (attempt.Amount <= 0 ? Outcome.Bad("There is nothing to pay.") : null, attempt, note);
    }

    public async Task<Outcome> StartAsync(ApplicationUser me, string? kind, string? target, CancellationToken ct)
    {
        var (problem, attempt, note) = await PrepareAsync(me, kind, target, Method, ct);
        if (problem != null) return problem;

        try
        {
            var answer = await jopacc.InitiateAsync(attempt.Amount, attempt.Currency, attempt.EndToEnd, note, ct);
            attempt.MessageId = answer.MessageId;
            attempt.InstructionId = answer.InstructionId;
            if (!Accepted(answer.Result)) attempt.Status = "rejected";
        }
        catch (JoPaccService.GatewayException ex)
        {
            attempt.Status = "failed";
            db.PaymentAttempts.Add(attempt);
            await db.SaveChangesAsync(ct);
            return Outcome.Gateway(ex.Message + " No money was taken.");
        }

        db.PaymentAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("CliQ payment {Message} started by {User} for {Kind} ({Amount} {Currency}).",
            attempt.MessageId, me.Id, attempt.Kind, attempt.Amount, attempt.Currency);
        return attempt.Status == "rejected"
            ? Outcome.Bad("CliQ did not accept this payment request. No money was taken.")
            : new Outcome(200, null, attempt);
    }

    public async Task<Outcome> ConfirmAsync(ApplicationUser me, string? messageId, CancellationToken ct)
    {
        var attempt = await db.PaymentAttempts.Include(a => a.Payment)
            .FirstOrDefaultAsync(a => a.MessageId == messageId && a.UserId == me.Id && a.Method == Method, ct);
        if (attempt == null) return new Outcome(404, "This payment was not found. Start again.");
        if (attempt.Status == "completed") return new Outcome(200, null, attempt, attempt.Payment);   // already done
        if (attempt.Status != "initiated") return Outcome.Bad("This payment was not accepted. Start a new payment.");

        JoPaccService.Answer answer;
        try { answer = await jopacc.StatusAsync(attempt.MessageId!, ct); }
        catch (JoPaccService.GatewayException ex) { return Outcome.Gateway(ex.Message); }

        if (!Accepted(answer.Result) || answer.Amount != attempt.Amount ||
            (answer.EndToEnd != null && answer.EndToEnd != attempt.EndToEnd) ||
            (answer.Currency != null && answer.Currency != attempt.Currency))
        {
            logger.LogWarning("CliQ payment {Message} not confirmed: {Result} {Amount}.", attempt.MessageId, answer.Result, answer.Amount);
            attempt.Status = "rejected";
            await db.SaveChangesAsync(ct);
            return Outcome.Bad("CliQ did not confirm this payment. No money was recorded.");
        }

        return await RecordAsync(me, attempt, attempt.MessageId!, ct);
    }

    // The order at PayPal, in dollars. The page is then sent to the address in ApproveUrl.
    public async Task<(Outcome Result, string? ApproveUrl)> StartPayPalAsync(ApplicationUser me, string? kind, string? target, string returnUrl, string cancelUrl, CancellationToken ct)
    {
        if (!PayPalService.IsReady(config)) return (Outcome.Bad("PayPal is not set up on this site."), null);
        var (problem, attempt, note) = await PrepareAsync(me, kind, target, PayPal, ct);
        if (problem != null) return (problem, null);
        if (attempt.Currency != "JOD") return (Outcome.Bad("PayPal is only ready for prices in dinars."), null);
        attempt.ChargedAmount = attempt.Kind == Subscription
            ? await db.Plans.Where(p => p.Name == "Plus").Select(p => p.MonthlyPrice).FirstAsync(ct)   // already in dollars
            : PayPalService.ToDollars(attempt.Amount, config);
        attempt.ChargedCurrency = PayPalService.Currency;
        db.PaymentAttempts.Add(attempt);
        try
        {
            var order = await paypal.CreateAsync(attempt.ChargedAmount.Value, attempt.EndToEnd, note, returnUrl, cancelUrl, ct);
            attempt.MessageId = order.Id;
            await db.SaveChangesAsync(ct);
            return (new Outcome(200, null, attempt), order.ApproveUrl);
        }
        catch (PayPalService.PayPalException ex)
        {
            attempt.Status = "failed";
            await db.SaveChangesAsync(ct);
            return (Outcome.Gateway(ex.Message + " No money was taken."), null);
        }
    }

    public async Task<Outcome> FinishPayPalAsync(ApplicationUser me, string? orderId, CancellationToken ct)
    {
        var attempt = await PayPalAttemptAsync(me, orderId, ct);
        if (attempt == null) return new Outcome(404, "This payment was not found. Start again.");
        if (attempt.Status == "completed") return new Outcome(200, null, attempt, attempt.Payment);   // the page was reloaded
        if (attempt.Status != "initiated") return Outcome.Bad("This payment was not accepted. Start a new payment.");

        // Checked again before any money is taken: the session may have been paid or cancelled meanwhile.
        var problem = attempt.Kind == Subscription
            ? await CheckSubscriptionAsync(me, await db.Families.FirstOrDefaultAsync(f => f.FamilyId == attempt.FamilyId, ct))
            : await CheckSessionAsync(me, await bookings.Query().FirstOrDefaultAsync(b => b.BookingId == attempt.BookingId, ct));
        if (problem != null) return await DoneMeanwhileAsync(me, orderId, ct) ?? problem;

        PayPalService.Capture taken;
        try { taken = await paypal.CaptureAsync(attempt.MessageId!, attempt.EndToEnd, ct); }
        catch (PayPalService.PayPalException ex) { return Outcome.Gateway(ex.Message); }

        if (taken.Status == "NOT_APPROVED") return Outcome.Bad("The payment was not approved at PayPal. No money was taken.");
        if (taken.Status == "PENDING") return Outcome.Bad("PayPal is still checking this payment. Reload this page in a little while.");
        if (taken.Status != "COMPLETED" || taken.Id == null || taken.Amount != attempt.ChargedAmount
            || taken.Currency != attempt.ChargedCurrency || taken.Reference != attempt.EndToEnd)
        {
            logger.LogWarning("PayPal order {Order} not confirmed: {Status} {Amount} {Currency}.", orderId, taken.Status, taken.Amount, taken.Currency);
            attempt.Status = "rejected";
            await db.SaveChangesAsync(ct);
            return Outcome.Bad("PayPal did not confirm this payment. Nothing was recorded.");
        }

        attempt.InstructionId = taken.Id;
        await db.SaveChangesAsync(ct);
        // The family was away at PayPal: what was read before the money was taken is read again from the database.
        db.ChangeTracker.Clear();
        attempt = (await PayPalAttemptAsync(me, orderId, ct))!;
        var recorded = await RecordAsync(me, attempt, taken.Id, ct);
        if (recorded.Payment != null) return recorded;

        // Taken but not usable (for example the session was cancelled in the same moment): the money goes back.
        try { await paypal.RefundAsync(taken.Id, attempt.EndToEnd, ct); }
        catch (PayPalService.PayPalException ex)
        {
            logger.LogError(ex, "PayPal payment {Capture} was taken, not recorded, and could not be returned.", taken.Id);
            return new Outcome(recorded.Status, recorded.Error + " Your payment number is " + taken.Id + ": send it to us and we will return the money.");
        }
        await db.PaymentAttempts.Where(a => a.PaymentAttemptId == attempt.PaymentAttemptId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, "refunded"), ct);
        return new Outcome(recorded.Status, recorded.Error + " The money was returned.");
    }

    public async Task CancelPayPalAsync(ApplicationUser me, string? orderId, CancellationToken ct)
    {
        await db.PaymentAttempts.Where(a => a.MessageId == orderId && a.UserId == me.Id && a.Method == PayPal && a.Status == "initiated")
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, "cancelled"), ct);
    }

    private Task<PaymentAttempt?> PayPalAttemptAsync(ApplicationUser me, string? orderId, CancellationToken ct) =>
        db.PaymentAttempts.Include(a => a.Payment).Include(a => a.Booking).FirstOrDefaultAsync(a => a.MessageId == orderId && a.UserId == me.Id && a.Method == PayPal, ct);

    // The same return address opened twice at once: the second one shows the payment that the first one recorded.
    private async Task<Outcome?> DoneMeanwhileAsync(ApplicationUser me, string? orderId, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return await PayPalAttemptAsync(me, orderId, ct) is { Status: "completed" } done ? new Outcome(200, null, done, done.Payment) : null;
    }

    // Writes the payment and opens what it paid for, all or nothing. Each attempt is recorded once, whatever arrives twice.
    private async Task<Outcome> RecordAsync(ApplicationUser me, PaymentAttempt attempt, string reference, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.PaymentAttempts.Where(a => a.PaymentAttemptId == attempt.PaymentAttemptId && a.Status == "initiated")
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, "completed"), ct) == 0)
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            var done = await db.PaymentAttempts.Include(a => a.Payment).Include(a => a.Booking).FirstAsync(a => a.PaymentAttemptId == attempt.PaymentAttemptId, ct);
            return done.Payment != null ? new Outcome(200, null, done, done.Payment) : Outcome.Bad("This payment was not accepted. Start a new payment.");
        }
        Payment? payment;
        if (attempt.Kind == Subscription)
        {
            var family = await db.Families.FirstOrDefaultAsync(f => f.FamilyId == attempt.FamilyId, ct);
            var error = await CheckSubscriptionAsync(me, family);
            if (error != null) return error;
            var plus = await db.Plans.FirstAsync(p => p.Name == "Plus", ct);
            var start = DateOnly.FromDateTime(DateTime.UtcNow);
            var subscription = new Subscription
            {
                FamilyId = family!.FamilyId, PlanId = plus.PlanId, Status = "active", StartDate = start, EndDate = start.AddMonths(1)
            };
            db.Subscriptions.Add(subscription);
            payment = new Payment
            {
                Subscription = subscription, UserId = me.Id, Amount = attempt.Amount, Currency = attempt.Currency, Status = "paid",
                CommissionRate = 0, Commission = 0, SpecialistNet = 0, PaidAt = DateTime.UtcNow,
                Reference = reference, Method = attempt.Method
            };
            db.Payments.Add(payment);
        }
        else
        {
            var booking = await bookings.Query().FirstOrDefaultAsync(b => b.BookingId == attempt.BookingId, ct);
            var error = await CheckSessionAsync(me, booking);
            if (error != null) return error;
            if (booking!.Price != attempt.Amount) return Outcome.Bad("The session fee changed. Reload the page and review it again.");
            payment = await bookings.RecordSessionPaymentAsync(booking, me.Id, reference, attempt.Method);
            if (payment == null) return Outcome.Bad("This session is already paid.");
        }

        attempt.Status = "completed";
        attempt.CompletedAt = DateTime.UtcNow;
        attempt.Payment = payment;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        logger.LogInformation("{Method} payment {Reference} confirmed for {Kind}.", attempt.Method, reference, attempt.Kind);
        return new Outcome(200, null, attempt, payment);
    }

    private async Task<Outcome?> CheckSubscriptionAsync(ApplicationUser me, Family? family)
    {
        if (family == null || !await families.IsMemberAsync(family.FamilyId, me.Id)) return Outcome.Forbidden;
        if (FamilyService.BillingUserId(family) != me.Id || family.BillingPaused)
            return Outcome.Bad("Only the billing manager can purchase or change the family plan.");
        var active = await families.ActiveSubscriptionAsync(family.FamilyId);
        if (active != null && active.Plan.MonthlyPrice > 0)
            return Outcome.Bad("Your family already has an active subscription. No second payment is needed.");
        return null;
    }

    private async Task<Outcome?> CheckSessionAsync(ApplicationUser me, Booking? booking)
    {
        if (booking == null) return new Outcome(404, "This appointment was not found. Reload the page.");
        if (!await families.CanAccessChildAsync(booking.ChildId, me.Id)) return Outcome.Forbidden;
        if (booking.Status != BookingService.Confirmed)
            return Outcome.Bad("You can pay once the specialist accepts the appointment.");
        if (booking.Payments.Any(p => p.Status != "failed")) return Outcome.Bad("This session is already paid.");
        if (booking.SessionDate.ToDateTime(booking.SessionTime) <= DateTime.Now) return Outcome.Bad("The time of this session has passed. Request another time.");
        return null;
    }

    private static bool Accepted(string? result) =>
        string.Equals(result, "Accepted", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(result, "ACSC", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(result, "ACCP", StringComparison.OrdinalIgnoreCase);
}
