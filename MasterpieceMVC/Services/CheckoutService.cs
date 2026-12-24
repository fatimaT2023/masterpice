using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// Paying through CliQ (JoPACC sandbox), in two steps:
//   1. StartAsync:   the server decides the amount from the database and sends the payment request to JoPACC.
//   2. ConfirmAsync: the server asks JoPACC for the status. Only when it is Accepted, with the same amount
//                    and our own reference, does it record the Payment and start the plan or confirm the session.
// The browser never sends an amount and never talks to JoPACC.
public class CheckoutService(
    ApplicationDbContext db,
    FamilyService families,
    BookingService bookings,
    JoPaccService jopacc,
    ILogger<CheckoutService> logger)
{
    public const string Subscription = "subscription", Session = "session", Method = "cliq";
    private const int AttemptsPerHour = 10;

    public record Outcome(int Status, string? Error, PaymentAttempt? Attempt = null, Payment? Payment = null)
    {
        public static Outcome Bad(string message) => new(400, message);
        public static readonly Outcome Forbidden = new(403, "Not allowed.");
        public static Outcome Gateway(string message) => new(502, message);
    }

    public string EnvironmentName => jopacc.EnvironmentName;

    public async Task<Outcome> StartAsync(ApplicationUser me, string? kind, string? target, CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddHours(-1);
        if (await db.PaymentAttempts.CountAsync(a => a.UserId == me.Id && a.CreatedAt > since, ct) >= AttemptsPerHour)
            return Outcome.Bad("Too many payment attempts. Please wait a little and try again.");

        var attempt = new PaymentAttempt
        {
            Kind = kind ?? "", UserId = me.Id, Status = "initiated", CreatedAt = DateTime.UtcNow,
            EndToEnd = "RAFIQ-" + Guid.NewGuid().ToString("N")
        };
        string note;
        if (kind == Subscription)
        {
            var family = await families.FindFamilyByClientIdAsync(target);
            var error = await CheckSubscriptionAsync(me, family);
            if (error != null) return error;
            var plus = await db.Plans.FirstAsync(p => p.Name == "Plus", ct);
            attempt.FamilyId = family!.FamilyId;
            attempt.Amount = plus.MonthlyPrice;
            attempt.Currency = "JOD";
            note = "RAFIQ Plus monthly plan";
        }
        else if (kind == Session)
        {
            var booking = await bookings.Query().FirstOrDefaultAsync(b => b.ClientId == target, ct);
            var error = await CheckSessionAsync(me, booking);
            if (error != null) return error;
            attempt.BookingId = booking!.BookingId;
            attempt.Amount = booking.Price;
            attempt.Currency = booking.Specialist.Currency;
            note = "RAFIQ session " + booking.ClientId;
        }
        else return Outcome.Bad("Choose what you are paying for.");

        if (attempt.Amount <= 0) return Outcome.Bad("There is nothing to pay.");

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
            .FirstOrDefaultAsync(a => a.MessageId == messageId && a.UserId == me.Id, ct);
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

        await using var tx = await db.Database.BeginTransactionAsync(ct);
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
                Reference = attempt.MessageId, Method = Method
            };
            db.Payments.Add(payment);
        }
        else
        {
            var booking = await bookings.Query().FirstOrDefaultAsync(b => b.BookingId == attempt.BookingId, ct);
            var error = await CheckSessionAsync(me, booking);
            if (error != null) return error;
            if (booking!.Price != attempt.Amount) return Outcome.Bad("The session fee changed. Reload the page and review it again.");
            payment = await bookings.RecordSessionPaymentAsync(booking, me.Id, attempt.MessageId!, Method);
            if (payment == null) return Outcome.Bad("This session is already paid.");
        }

        attempt.Status = "completed";
        attempt.CompletedAt = DateTime.UtcNow;
        attempt.Payment = payment;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        logger.LogInformation("CliQ payment {Message} confirmed for {Kind}.", attempt.MessageId, attempt.Kind);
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
