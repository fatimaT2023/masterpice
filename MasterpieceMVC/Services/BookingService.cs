using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// Appointments, session payments, session notes, reviews and specialist working hours.
// Every change the pages send is compared with what is stored, and only the allowed step for that role is applied:
//   parent:      request → cancel / accept or decline a proposed time / pay (demo) / review a completed session
//   specialist:  accept / decline / propose another time / complete (after the session started and was paid)
//   admin:       record the specialist transfer / record the refund of a cancelled paid session
// Prices, commission, dates of each step and history are worked out here, never taken from the browser.
public partial class BookingService(ApplicationDbContext db, FamilyService families, SpecialistDirectory directory, NotificationService notices, EmailService email)
{
    public const string Requested = "requested", Confirmed = "confirmed", Proposed = "reschedule_proposed",
        Completed = "completed", Cancelled = "cancelled";
    public static readonly string[] Live = [Requested, Confirmed, Proposed];
    public static readonly string[] DayKeys = ["sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday"];
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex ClientIdPattern();
    [GeneratedRegex(@"^(\d{1,2}):(\d{2})(?:\s*(AM|PM))?$", RegexOptions.IgnoreCase)]
    private static partial Regex TimePattern();

    public record Result(int Status, string? Message)
    {
        public static readonly Result Ok = new(200, null);
        public static Result Bad(string message) => new(400, message);
        public static readonly Result Forbidden = new(403, "Not allowed.");
        public static readonly Result NotFound = new(404, "This appointment was not found. Reload the page.");
    }

    public IQueryable<Booking> Query() => db.Bookings
        .Include(b => b.Child)
        .Include(b => b.Specialist).ThenInclude(s => s.User)
        .Include(b => b.Specialist).ThenInclude(s => s.Specialty)
        .Include(b => b.Payments)
        .Include(b => b.Review)
        .Include(b => b.SessionNote);

    // ================= reading (what the pages get) =================

    public static string TimeText(TimeOnly t) => t.ToString("h:mm tt", Inv);
    public static string DateText(DateOnly d) => d.ToString("yyyy-MM-dd", Inv);

    public static bool TryTime(string? text, out TimeOnly time)
    {
        time = default;
        var m = TimePattern().Match((text ?? "").Trim());
        if (!m.Success) return false;
        int h = int.Parse(m.Groups[1].Value, Inv), min = int.Parse(m.Groups[2].Value, Inv);
        if (m.Groups[3].Success)
        {
            if (h is < 1 or > 12) return false;
            h = h % 12 + (m.Groups[3].Value.Equals("PM", StringComparison.OrdinalIgnoreCase) ? 12 : 0);
        }
        if (h > 23 || min > 59) return false;
        time = new TimeOnly(h, min);
        return true;
    }

    public static bool TryDate(string? text, out DateOnly date) =>
        DateOnly.TryParseExact(text ?? "", "yyyy-MM-dd", Inv, DateTimeStyles.None, out date);

    private static Payment? PaymentOf(Booking b) =>
        b.Payments.Where(p => p.Status != "failed").OrderByDescending(p => p.PaidAt).FirstOrDefault();

    public static JsonObject ToClient(Booking b)
    {
        var data = SpecialistDirectory.ParseObject(b.DataJson);
        var r = new JsonObject
        {
            ["id"] = b.ClientId,
            ["status"] = b.Status,
            ["childId"] = b.Child.ClientId,
            ["childName"] = b.Child.Name,
            ["parentId"] = b.UserId,
            ["createdBy"] = b.UserId,
            ["specialistId"] = b.Specialist.ClientId,
            ["specialistName"] = b.Specialist.User.FullName,
            ["specialty"] = b.Specialist.Specialty.NameEn,
            ["consultationType"] = b.ConsultationType,
            ["date"] = DateText(b.SessionDate),
            ["dateLabel"] = DateText(b.SessionDate),
            ["time"] = TimeText(b.SessionTime),
            ["durationMinutes"] = data["durationMinutes"]?.DeepClone() ?? 60,
            ["reason"] = b.Reason ?? "",
            ["price"] = b.Price,
            ["currency"] = b.Specialist.Currency,
            ["requestedAt"] = b.CreatedAt.ToString("o"),
            ["createdAt"] = b.CreatedAt.ToString("o"),
            ["updatedAt"] = b.UpdatedAt.ToString("o"),
            ["isDemo"] = false
        };
        foreach (var key in new[] { "history", "proposal", "acceptedAt", "declinedAt", "declineReason", "cancelledBy",
                     "cancelledByName", "cancelledAt", "cancelReason", "completedAt", "familyQuestions", "familyQuestionsAt" })
            if (data[key] != null) r[key] = data[key]!.DeepClone();

        var p = PaymentOf(b);
        if (p != null)
        {
            r["paidAt"] = p.PaidAt?.ToString("o");
            r["sessionPayment"] = new JsonObject
            {
                ["status"] = p.Status, ["amount"] = p.Amount, ["currency"] = p.Currency,
                ["commissionRate"] = p.CommissionRate * 100, ["commission"] = p.Commission, ["specialistNet"] = p.SpecialistNet,
                ["payoutStatus"] = p.PayoutStatus, ["reference"] = p.Reference, ["provider"] = MethodName(p),
                ["paidAt"] = p.PaidAt?.ToString("o"), ["payerId"] = p.UserId, ["refundTo"] = "original_payment_method",
                ["transferredAt"] = p.TransferredAt?.ToString("o"), ["refundedAt"] = p.RefundedAt?.ToString("o"), ["isDemo"] = p.Method == null, ["isSandbox"] = p.Method != null
            };
        }
        else
        {
            var status = b.Status switch
            {
                Requested => "pending",
                Proposed => data["acceptedAt"] != null ? "due" : "pending",
                Cancelled => "not_charged",
                _ => "due"
            };
            r["sessionPayment"] = new JsonObject
            {
                ["status"] = status, ["amount"] = b.Price, ["currency"] = b.Specialist.Currency, ["payoutStatus"] = "not_due", ["isDemo"] = true
            };
        }
        if (b.Review != null)
            r["review"] = new JsonObject { ["rating"] = b.Review.Rating, ["comment"] = b.Review.Comment, ["createdAt"] = b.Review.CreatedAt.ToString("o") };
        return r;
    }

    // rafiqBookings, rafiqMeetingRooms and (for the specialist / admin) rafiqConsultations.
    public async Task FillAsync(Dictionary<string, string?> data, IQueryable<Booking> visible, bool withNotes)
    {
        var list = await visible.AsNoTracking().OrderByDescending(b => b.CreatedAt).ToListAsync();
        data["rafiqBookings"] = new JsonArray(list.Select(b => (JsonNode)ToClient(b)).ToArray()).ToJsonString();

        var rooms = new JsonArray();
        // The room name is given only once the session is paid.
        foreach (var b in list.Where(b => b.ConsultationType == "online" && (b.Status is Confirmed or Completed) && PaymentOf(b) is { Status: "paid" }))
        {
            var room = SpecialistDirectory.ParseObject(b.DataJson)["roomName"]?.GetValue<string>();
            if (room != null) rooms.Add(new JsonObject { ["bookingId"] = b.ClientId, ["roomName"] = room, ["createdAt"] = b.CreatedAt.ToString("o") });
        }
        data["rafiqMeetingRooms"] = rooms.ToJsonString();

        if (withNotes)
            data["rafiqConsultations"] = new JsonArray(list.Where(b => b.SessionNote != null).Select(b => (JsonNode)new JsonObject
            {
                ["id"] = "consultation_" + b.ClientId,
                ["bookingId"] = b.ClientId,
                ["specialistId"] = b.Specialist.ClientId,
                ["childId"] = b.Child.ClientId,
                ["childName"] = b.Child.Name,
                ["status"] = b.Status == Completed ? "completed" : "in_progress",
                ["sessionNotes"] = b.SessionNote!.Notes ?? "",
                ["observations"] = b.SessionNote.Observations ?? "",
                ["nextSteps"] = b.SessionNote.NextSteps ?? "",
                ["createdAt"] = b.CreatedAt.ToString("o"),
                ["updatedAt"] = b.UpdatedAt.ToString("o"),
                ["completedAt"] = b.SessionNote.CompletedAt?.ToString("o")
            }).ToArray()).ToJsonString();
    }

    // rafiqAvailability_<specialist id>: working hours, plus the times already taken (date and time only, nothing else).
    public async Task FillAvailabilityAsync(Dictionary<string, string?> data, IReadOnlyCollection<Specialist> specialists)
    {
        var ids = specialists.Select(s => s.SpecialistId).ToList();
        var rows = await db.SpecialistAvailabilities.AsNoTracking().Where(a => ids.Contains(a.SpecialistId)).ToListAsync();
        var today = DateOnly.FromDateTime(DateTime.Now);
        var taken = await db.Bookings.AsNoTracking()
            .Where(b => ids.Contains(b.SpecialistId) && b.Status != Cancelled && b.SessionDate >= today)
            .Select(b => new { b.SpecialistId, b.SessionDate, b.SessionTime }).ToListAsync();
        foreach (var s in specialists)
        {
            var mine = rows.Where(a => a.SpecialistId == s.SpecialistId).ToList();
            if (mine.Count == 0) { data["rafiqAvailability_" + s.ClientId] = null; continue; }
            var week = new JsonObject();
            for (var d = 0; d < 7; d++)
            {
                var row = mine.FirstOrDefault(a => (int)a.DayOfWeek == d);
                week[DayKeys[d]] = new JsonObject
                {
                    ["enabled"] = row != null,
                    ["start"] = (row?.StartTime ?? new TimeOnly(9, 0)).ToString("HH:mm", Inv),
                    ["end"] = (row?.EndTime ?? new TimeOnly(17, 0)).ToString("HH:mm", Inv)
                };
            }
            data["rafiqAvailability_" + s.ClientId] = new JsonObject
            {
                ["specialistId"] = s.ClientId,
                ["slotDuration"] = mine[0].SlotMinutes,
                ["weeklySchedule"] = week,
                ["configured"] = true,
                ["bookedSlots"] = new JsonArray(taken.Where(t => t.SpecialistId == s.SpecialistId)
                    .Select(t => (JsonNode)new JsonObject { ["date"] = DateText(t.SessionDate), ["time"] = TimeText(t.SessionTime) }).ToArray())
            }.ToJsonString();
        }
    }

    // Records a session payment that CliQ (JoPACC) or PayPal confirmed. The price and commission come from the database.
    public async Task<Payment?> RecordSessionPaymentAsync(Booking b, string userId, string reference, string method)
    {
        if (b.Status != Confirmed || PaymentOf(b) != null) return null;
        var rate = await directory.CommissionRateAsync();
        var commission = Math.Round(b.Price * rate / 100, 2);
        var payment = new Payment
        {
            BookingId = b.BookingId, UserId = userId, Amount = b.Price, Currency = b.Specialist.Currency, Status = "paid",
            CommissionRate = rate / 100, Commission = commission, SpecialistNet = b.Price - commission,
            PayoutStatus = "held", PaidAt = DateTime.UtcNow, Reference = reference, Method = method
        };
        db.Payments.Add(payment);
        b.Payments.Add(payment);
        var data = SpecialistDirectory.ParseObject(b.DataJson);
        data["roomName"] ??= "Rafiq-" + Guid.NewGuid();   // the family and the specialist enter the same room
        Log(data, "parent", "pay", new JsonObject { ["method"] = method, ["reference"] = reference });
        b.DataJson = data.ToJsonString();
        b.UpdatedAt = DateTime.UtcNow;
        return payment;
    }

    public static string MethodName(Payment p) => p.Method ?? "orange_money_demo";

    // Session and plan payments: rafiqPayments (read-only for the pages).
    public static JsonObject PaymentToClient(Payment p) => new()
    {
        ["id"] = p.Reference ?? "PAY-" + p.PaymentId,
        ["type"] = p.BookingId != null ? "session" : "subscription",
        ["bookingId"] = p.Booking?.ClientId,
        ["subscriptionId"] = p.SubscriptionId != null ? "sub_" + p.SubscriptionId : null,
        ["familyId"] = p.Subscription != null ? FamilyService.FamilyPrefix + p.Subscription.Family.UserId : null,
        ["plan"] = p.Subscription != null ? "RAFIQ " + p.Subscription.Plan.Name : null,
        ["parentId"] = p.UserId,
        ["payerId"] = p.UserId,
        ["amount"] = p.Amount,
        ["currency"] = p.Currency,
        ["status"] = p.Status,
        ["method"] = p.Method switch { "cliq" => "CliQ · JoPACC sandbox", "paypal" => "PayPal · sandbox", _ => "Demo payment" },
        ["reference"] = p.Reference,
        ["commission"] = p.Commission,
        ["specialistNet"] = p.SpecialistNet,
        ["payoutStatus"] = p.PayoutStatus,
        ["createdAt"] = p.PaidAt?.ToString("o")
    };

    public async Task FillPaymentsAsync(Dictionary<string, string?> data, IQueryable<Payment> visible)
    {
        var list = await visible.Include(p => p.Booking).Include(p => p.Subscription!).ThenInclude(s => s.Plan)
            .Include(p => p.Subscription!).ThenInclude(s => s.Family)
            .AsNoTracking().OrderByDescending(p => p.PaidAt).ToListAsync();
        data["rafiqPayments"] = new JsonArray(list.Select(p => (JsonNode)PaymentToClient(p)).ToArray()).ToJsonString();
    }

    // Average rating and number of reviews per specialist.
    public async Task<Dictionary<int, (double Rating, int Count)>> RatingsAsync() =>
        (await db.Reviews.AsNoTracking().Select(r => new { r.Booking.SpecialistId, r.Rating }).ToListAsync())
        .GroupBy(r => r.SpecialistId)
        .ToDictionary(g => g.Key, g => (Math.Round(g.Average(r => r.Rating), 1), g.Count()));

    // ================= slot rules =================

    private async Task<string?> CheckSlotAsync(int specialistId, DateOnly date, TimeOnly time, int? ignoreBookingId)
    {
        var start = date.ToDateTime(time);
        if (start <= DateTime.Now) return "Choose a time in the future.";
        if (start > DateTime.Now.AddMonths(6)) return "Choose a date within the next 6 months.";
        var rows = await db.SpecialistAvailabilities
            .Where(a => a.SpecialistId == specialistId && a.DayOfWeek == date.DayOfWeek).ToListAsync();
        var fits = rows.Any(a => a.SlotMinutes > 0 && time >= a.StartTime &&
                                 (time - a.StartTime).TotalMinutes % a.SlotMinutes == 0 &&
                                 time.ToTimeSpan() + TimeSpan.FromMinutes(a.SlotMinutes) <= a.EndTime.ToTimeSpan());
        if (!fits) return "The specialist is not available at this time. Choose one of the shown times.";
        if (await db.Bookings.AnyAsync(b => b.SpecialistId == specialistId && b.SessionDate == date && b.SessionTime == time &&
                                            b.Status != Cancelled && b.BookingId != ignoreBookingId))
            return "This time was just booked. Please choose another time.";
        return null;
    }

    /// <summary>The free times of the next two weeks, by the same rules as CheckSlotAsync.</summary>
    public async Task<List<(DateOnly Day, List<TimeOnly> Times)>> FreeTimesAsync(int specialistId, int ignoreBookingId, int days = 14)
    {
        var hours = await db.SpecialistAvailabilities.AsNoTracking().Where(a => a.SpecialistId == specialistId && a.SlotMinutes > 0).ToListAsync();
        var first = DateOnly.FromDateTime(DateTime.Now);
        // The time of this appointment itself is not another time, so it counts as taken too.
        var taken = (await db.Bookings.AsNoTracking().Where(b => b.SpecialistId == specialistId && b.SessionDate >= first && b.SessionDate <= first.AddDays(days) &&
            (b.Status != Cancelled || b.BookingId == ignoreBookingId)).Select(b => new { b.SessionDate, b.SessionTime }).ToListAsync()).Select(b => b.SessionDate.ToDateTime(b.SessionTime)).ToHashSet();
        var list = new List<(DateOnly, List<TimeOnly>)>();
        for (var d = first; d <= first.AddDays(days); d = d.AddDays(1))
        {
            var times = new SortedSet<TimeOnly>();
            foreach (var a in hours.Where(h => h.DayOfWeek == d.DayOfWeek))
                for (var t = a.StartTime.ToTimeSpan(); t + TimeSpan.FromMinutes(a.SlotMinutes) <= a.EndTime.ToTimeSpan(); t += TimeSpan.FromMinutes(a.SlotMinutes))
                    if (d.ToDateTime(TimeOnly.FromTimeSpan(t)) is var at && at > DateTime.Now && !taken.Contains(at)) times.Add(TimeOnly.FromTimeSpan(t));
            if (times.Count > 0) list.Add((d, times.ToList()));
        }
        return list;
    }

    private static string? Str(JsonObject? o, string key) =>
        o?[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static string Clip(string? text, int max) { text = (text ?? "").Trim(); return text.Length > max ? text[..max] : text; }

    private static void Log(JsonObject data, string by, string action, JsonObject? extra = null)
    {
        var history = data["history"] as JsonArray ?? new JsonArray();
        var entry = new JsonObject { ["at"] = DateTime.UtcNow.ToString("o"), ["by"] = by, ["action"] = action };
        if (extra != null) foreach (var (k, v) in extra) entry[k] = v?.DeepClone();
        history.Add(entry);
        data["history"] = history;
    }

    private async Task<Result> SaveAsync(Booking b, JsonObject data, string? noticeTitle = null, string? noticeMessage = null)
    {
        b.DataJson = data.ToJsonString();
        b.UpdatedAt = DateTime.UtcNow;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Result.Bad("This time was just booked. Please choose another time."); }
        // A specialist's decision reaches the child's family.
        if (noticeTitle != null)
            await notices.ForChildAsync(b.Child, b.Status == Cancelled ? "cancelled" : "booking", noticeTitle, noticeMessage ?? "",
                "Bookings", b.Specialist.UserId);
        return Result.Ok;
    }

    // ================= parent =================

    /// <summary>The review of a finished session, from the specialist's page.</summary>
    /// <returns>What is wrong, or null when it was saved.</returns>
    public async Task<Words?> ReviewAsync(ApplicationUser me, string? booking, int stars, string? text, bool showName)
    {
        if (stars is < 1 or > 5) return new("Choose the stars first.", "اختاروا النجوم أول.");
        if (!await db.Bookings.AnyAsync(b => b.ClientId == booking && b.Status == Completed && b.Review == null)) return new("This session was already reviewed.", "هالجلسة إلها تقييم من قبل.");
        var result = await ParentSaveAsync(me, new JsonObject { ["id"] = booking, ["review"] = new JsonObject { ["rating"] = stars, ["comment"] = text, ["showName"] = showName } });
        return result == Result.Ok ? null : new("The review was not saved. Try again.", "ما انحفظ التقييم. جربوا مرة ثانية.");
    }

    public async Task<Result> ParentSaveAsync(ApplicationUser me, JsonObject input)
    {
        var clientId = Str(input, "id");
        if (clientId == null || !ClientIdPattern().IsMatch(clientId)) return Result.Bad("Invalid appointment id.");
        var b = await Query().FirstOrDefaultAsync(x => x.ClientId == clientId);
        if (b == null) return await RequestAsync(me, clientId, input);
        if (!await families.CanAccessChildAsync(b.ChildId, me.Id)) return Result.Forbidden;

        var data = SpecialistDirectory.ParseObject(b.DataJson);
        var status = Str(input, "status");
        var now = DateTime.UtcNow.ToString("o");

        // Cancel (also "decline the proposed time").
        if (status is Cancelled or "canceled" && Live.Contains(b.Status))
        {
            var declinedProposal = b.Status == Proposed;
            var reason = declinedProposal ? "Declined the proposed time" : Clip(Str(input, "cancelReason"), 500);
            b.Status = Cancelled;
            data["cancelledBy"] = "parent";
            data["cancelledByName"] = me.FullName;
            data["cancelledAt"] = now;
            data["cancelReason"] = reason;
            if (declinedProposal && data["proposal"] is JsonObject pr) pr["declinedAt"] = now;
            var paid = PaymentOf(b);
            if (paid is { Status: "paid" })
            {
                paid.Status = "refund_pending";      // full refund, recorded by an administrator
                paid.PayoutStatus = "blocked";
            }
            Log(data, "parent", declinedProposal ? "declineProposal" : "cancel", new JsonObject { ["reason"] = reason });
            return await SaveAsync(b, data);
        }

        // Accept the time the specialist proposed.
        if (b.Status == Proposed && status == Confirmed)
        {
            if (data["proposal"] is not JsonObject pr || !TryDate(Str(pr, "date"), out var d) || !TryTime(Str(pr, "time"), out var t))
                return Result.Bad("The proposed time could not be read.");
            var error = await CheckSlotAsync(b.SpecialistId, d, t, b.BookingId);
            if (error != null) return Result.Bad(error);
            b.SessionDate = d;
            b.SessionTime = t;
            b.Status = Confirmed;
            data["acceptedAt"] ??= now;
            pr["acceptedAt"] = now;
            Log(data, "parent", "acceptProposal", new JsonObject { ["date"] = DateText(d), ["time"] = TimeText(t) });
            return await SaveAsync(b, data);
        }

        // Payment after the specialist accepted: only CheckoutService records it, after CliQ (JoPACC) confirms.
        if (b.Status == Confirmed && Str(input["sessionPayment"] as JsonObject, "status") == "paid" && PaymentOf(b) == null)
            return Result.Bad("Pay for this session through CliQ first.");

        // Review, once, after the session was completed.
        if (b.Status == Completed && input["review"] is JsonObject review && b.Review == null)
        {
            if (review["rating"] is not JsonValue rv || !rv.TryGetValue<int>(out var rating) || rating is < 1 or > 5)
                return Result.Bad("Choose a rating from 1 to 5 stars.");
            var comment = Clip(Str(review, "comment"), 1000);
            db.Reviews.Add(new Review { BookingId = b.BookingId, Rating = rating, Comment = comment.Length == 0 ? null : comment, UserId = me.Id,
                ShowName = review["showName"] is JsonValue named && named.TryGetValue<bool>(out var show) && show, CreatedAt = DateTime.UtcNow });
            Log(data, "parent", "review");
            return await SaveAsync(b, data);
        }

        return Result.Ok;   // display-only fields; nothing the parent may change
    }

    private async Task<Result> RequestAsync(ApplicationUser me, string clientId, JsonObject input)
    {
        var child = await db.Children.FirstOrDefaultAsync(c => c.ClientId == Str(input, "childId"));
        if (child == null || !await families.CanAccessChildAsync(child.ChildId, me.Id)) return Result.Forbidden;
        if (child.ArchivedAt != null) return Result.Bad("This child's profile is archived.");

        var s = await db.Specialists.Include(x => x.User).FirstOrDefaultAsync(x => x.ClientId == Str(input, "specialistId"));
        if (s == null || s.VerificationStatus != "approved" || s.User.Status != "active")
            return Result.Bad("This specialist is not available for requests.");

        var type = Str(input, "consultationType");
        if (!(type == "online" && s.OffersOnline) && !(type == "in-person" && s.OffersInPerson))
            return Result.Bad("Choose a session type this specialist offers.");
        if (!TryDate(Str(input, "date"), out var date) || !TryTime(Str(input, "time"), out var time))
            return Result.Bad("This date or time is not valid.");
        var reason = (Str(input, "reason") ?? "").Trim();
        if (reason.Length > 500) return Result.Bad("Keep the note under 500 characters.");
        // A request whose time passed without an answer no longer blocks a new one.
        var (today, clock) = (DateOnly.FromDateTime(DateTime.Now), TimeOnly.FromDateTime(DateTime.Now));
        if (await db.Bookings.AnyAsync(b => b.ChildId == child.ChildId && b.SpecialistId == s.SpecialistId && b.Status == Requested
                                            && (b.SessionDate > today || (b.SessionDate == today && b.SessionTime > clock))))
            return Result.Bad("You already have a pending request with this specialist for this child. Wait for a reply or cancel it first.");
        var error = await CheckSlotAsync(s.SpecialistId, date, time, null);
        if (error != null) return Result.Bad(error);

        var slot = await db.SpecialistAvailabilities.Where(a => a.SpecialistId == s.SpecialistId).Select(a => a.SlotMinutes).FirstAsync();
        var data = new JsonObject { ["durationMinutes"] = slot, ["roomName"] = "Rafiq-" + Guid.NewGuid() };
        Log(data, "parent", "requested", new JsonObject { ["date"] = DateText(date), ["time"] = TimeText(time) });
        var booking = new Booking
        {
            ClientId = clientId, ChildId = child.ChildId, UserId = me.Id, SpecialistId = s.SpecialistId,
            SessionDate = date, SessionTime = time, ConsultationType = type!, Status = Requested,
            Reason = reason.Length == 0 ? null : reason, Price = s.SessionFee, CreatedAt = DateTime.UtcNow
        };
        db.Bookings.Add(booking);
        return await SaveAsync(booking, data);
    }

    // ================= specialist =================

    public async Task<Result> SpecialistSaveAsync(Specialist me, JsonObject input)
    {
        var b = await Query().FirstOrDefaultAsync(x => x.ClientId == Str(input, "id"));
        if (b == null) return Result.NotFound;
        if (b.SpecialistId != me.SpecialistId) return Result.Forbidden;
        var data = SpecialistDirectory.ParseObject(b.DataJson);
        var status = Str(input, "status");
        var now = DateTime.UtcNow.ToString("o");

        if (b.Status == Requested && status == Confirmed)
        {
            if (b.SessionDate.ToDateTime(b.SessionTime) <= DateTime.Now) return Result.Bad("The time of this request has passed. Suggest another time instead.");
            b.Status = Confirmed;
            data["acceptedAt"] = now;
            Log(data, "specialist", "accept");
            var saved = await SaveAsync(b, data, "Appointment confirmed", b.Specialist.User.FullName + " confirmed the session on " + DateText(b.SessionDate) + ".");
            if (saved == Result.Ok)
            {
                var to = await db.Users.Where(u => u.Id == b.UserId && u.Status == "active").Select(u => u.Email).FirstOrDefaultAsync();
                var arTime = b.SessionTime.ToString("h:mm", Inv) + (b.SessionTime.Hour < 12 ? " صباحًا" : " مساءً");
                email.Queue(to, "تأكد موعدكم · Your RAFIQ appointment is confirmed",
                    "جلستكم تأكدت. افتحوا مواعيدكم لتشوفوا التفاصيل والدفع.",
                    "Your session is confirmed. Open your appointments for the details and payment.",
                    "مواعيدي", "My appointments", "/Parent/Bookings", null, true,
                    (new("Specialist", "الأخصائي"), new(b.Specialist.User.FullName, b.Specialist.User.FullName)), (new("Day", "اليوم"), Words.Date(b.SessionDate, "dddd d MMMM yyyy")),
                    (new("Time", "الساعة"), new(TimeText(b.SessionTime), arTime)), (new("Session", "الجلسة"), b.ConsultationType == "online" ? new("Online", "أونلاين") : new("In person", "حضوري")));
            }
            return saved;
        }
        if (b.Status == Requested && status is Cancelled or "canceled")
        {
            var reason = Clip(Str(input, "declineReason"), 500);
            b.Status = Cancelled;
            data["cancelledBy"] = "specialist";
            data["cancelledAt"] = now;
            data["declinedAt"] = now;
            data["declineReason"] = reason;
            Log(data, "specialist", "reject", new JsonObject { ["reason"] = reason });
            return await SaveAsync(b, data, "Appointment request declined", b.Specialist.User.FullName + " could not take this request. You can choose another time or specialist.");
        }
        if (b.Status is Requested or Confirmed && status == Proposed)
        {
            var pr = input["proposal"] as JsonObject;
            if (!TryDate(Str(pr, "date"), out var d) || !TryTime(Str(pr, "time"), out var t)) return Result.Bad("Choose a valid new date and time.");
            if (d == b.SessionDate && t == b.SessionTime) return Result.Bad("Choose a different date or time.");
            var error = await CheckSlotAsync(b.SpecialistId, d, t, b.BookingId);
            if (error != null) return Result.Bad(error);
            var note = Clip(Str(pr, "note"), 500);
            data["proposal"] = new JsonObject
            {
                ["date"] = DateText(d), ["time"] = TimeText(t), ["note"] = note, ["proposedAt"] = now,
                ["previous"] = new JsonObject { ["date"] = DateText(b.SessionDate), ["time"] = TimeText(b.SessionTime), ["status"] = b.Status }
            };
            b.Status = Proposed;
            Log(data, "specialist", "propose", new JsonObject { ["date"] = DateText(d), ["time"] = TimeText(t), ["reason"] = note });
            return await SaveAsync(b, data, "New time proposed", b.Specialist.User.FullName + " proposed " + DateText(d) + " at " + TimeText(t) + ". Accept it or cancel.");
        }
        if (b.Status == Confirmed && status == Completed)
        {
            var paid = PaymentOf(b);
            if (paid is not { Status: "paid" }) return Result.Bad("The family has not confirmed this session with payment yet.");
            if (b.SessionDate.ToDateTime(b.SessionTime) > DateTime.Now) return Result.Bad("You can mark the session completed after it starts.");
            b.Status = Completed;
            data["completedAt"] = now;
            if (paid.PayoutStatus == "held") paid.PayoutStatus = "pending";   // due to the specialist now
            if (b.SessionNote == null) db.SessionNotes.Add(new SessionNote { BookingId = b.BookingId, CompletedAt = DateTime.UtcNow });
            else b.SessionNote.CompletedAt ??= DateTime.UtcNow;
            Log(data, "specialist", "complete");
            return await SaveAsync(b, data, "Session completed", "The specialist’s report will appear on the appointment when it is sent.");
        }
        return Result.Ok;
    }

    public async Task<Result> SaveNotesAsync(Specialist me, JsonObject input)
    {
        var b = await Query().FirstOrDefaultAsync(x => x.ClientId == Str(input, "bookingId"));
        if (b == null) return Result.NotFound;
        if (b.SpecialistId != me.SpecialistId) return Result.Forbidden;
        string notes = Str(input, "sessionNotes") ?? "", observations = Str(input, "observations") ?? "", next = Str(input, "nextSteps") ?? "";
        if (notes.Length > 3000 || observations.Length > 2000 || next.Length > 1500) return Result.Bad("The session notes are too long.");
        var row = b.SessionNote;
        if (row == null && notes.Trim().Length + observations.Trim().Length + next.Trim().Length == 0) return Result.Ok;   // empty workspace opened
        if (b.Status is not (Confirmed or Completed)) return Result.Bad("Session notes can be written for accepted sessions only.");
        if (row == null) { row = new SessionNote { BookingId = b.BookingId }; db.SessionNotes.Add(row); }
        row.Notes = notes;
        row.Observations = observations;
        row.NextSteps = next;
        if (b.Status == Completed) row.CompletedAt ??= DateTime.UtcNow;
        b.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    public async Task<Result> SaveAvailabilityAsync(Specialist me, JsonObject input)
    {
        if (input["slotDuration"] is not JsonValue sv || !sv.TryGetValue<int>(out var slot) || slot is < 15 or > 180 || slot % 5 != 0)
            return Result.Bad("Choose a session length between 15 and 180 minutes.");
        if (input["weeklySchedule"] is not JsonObject week) return Result.Bad("The weekly schedule could not be read.");
        var rows = new List<SpecialistAvailability>();
        for (var d = 0; d < 7; d++)
        {
            if (week[DayKeys[d]] is not JsonObject day) continue;
            if (day["enabled"] is not JsonValue ev || !ev.TryGetValue<bool>(out var enabled) || !enabled) continue;
            if (!TimeOnly.TryParseExact(Str(day, "start"), "HH:mm", Inv, DateTimeStyles.None, out var start) ||
                !TimeOnly.TryParseExact(Str(day, "end"), "HH:mm", Inv, DateTimeStyles.None, out var end))
                return Result.Bad("Enter the start and end time for each working day.");
            if (end <= start) return Result.Bad("End time must be later than start time.");
            if ((end - start).TotalMinutes < slot) return Result.Bad("A working period must be at least as long as the selected session duration.");
            rows.Add(new SpecialistAvailability { SpecialistId = me.SpecialistId, DayOfWeek = (DayOfWeek)d, StartTime = start, EndTime = end, SlotMinutes = slot });
        }
        if (rows.Count == 0) return Result.Bad("Turn on at least one working day.");
        db.SpecialistAvailabilities.RemoveRange(db.SpecialistAvailabilities.Where(a => a.SpecialistId == me.SpecialistId));
        db.SpecialistAvailabilities.AddRange(rows);
        await db.SaveChangesAsync();   // booked appointments keep their time
        return Result.Ok;
    }

    // ================= admin =================

    /// <summary>The team cancels a session that is still open. A paid one goes to the refunds, and both sides are told why.</summary>
    public async Task<(bool Ok, Words Text)> AdminCancelAsync(ApplicationUser admin, string? id, string? reason)
    {
        if (await Query().FirstOrDefaultAsync(x => x.ClientId == id) is not { } b) return (false, new("This session no longer exists.", "هذه الجلسة لم تعد موجودة."));
        if (!Live.Contains(b.Status)) return (false, new("This session is already finished or cancelled.", "هذه الجلسة انتهت أو أُلغيت من قبل."));
        reason = reason?.ReplaceLineEndings(" ").Trim() ?? "";
        if (reason.Length is < 5 or > 400) return (false, new("Write the reason, from 5 to 400 characters.", "اكتب السبب، من 5 إلى 400 حرف."));
        var (data, now) = (SpecialistDirectory.ParseObject(b.DataJson), DateTime.UtcNow.ToString("o"));
        b.Status = Cancelled;
        data["cancelledBy"] = "admin";
        data["cancelledAt"] = now;
        data["cancelReason"] = reason;
        var paid = PaymentOf(b) is { Status: "paid" } p ? p : null;
        if (paid != null) { paid.Status = "refund_pending"; paid.PayoutStatus = "blocked"; }
        Log(data, "admin", "cancel", new JsonObject { ["reason"] = reason });
        db.AdminActions.Add(new AdminAction { UserId = admin.Id, TargetUserId = b.UserId, SpecialistId = b.SpecialistId, ActionType = "session-cancelled", Reason = reason, DetailsJson = new JsonObject { ["bookingId"] = b.ClientId }.ToJsonString() });
        var (doctor, day) = (b.Specialist.User.FullName, DateText(b.SessionDate));
        b.DataJson = data.ToJsonString();
        b.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await notices.ForChildAsync(b.Child, "cancelled", "Appointment cancelled", $"The RAFIQ team cancelled the session with {doctor} on {day}. Reason: {reason}", "Bookings", null);

        var (when, whenAr) = ($"{b.SessionDate.ToString("d MMMM yyyy", Inv)} at {TimeText(b.SessionTime)}", $"{b.SessionDate.ToString("d/M/yyyy", Inv)} الساعة {b.SessionTime.ToString("h:mm", Inv)}{(b.SessionTime.Hour < 12 ? " صباحًا" : " مساءً")}");
        var parent = await db.Users.Where(u => u.Id == b.UserId).Select(u => u.FullName).FirstOrDefaultAsync();
        var people = await db.Users.Where(u => (u.Id == b.UserId || u.Id == b.Specialist.UserId) && u.Status == "active").Select(u => new { u.Id, u.Email }).ToListAsync();
        foreach (var to in people)
        {
            var family = to.Id == b.UserId;
            email.Queue(to.Email, "أُلغيت الجلسة · A RAFIQ session was cancelled",
                $"ألغى فريق رفيق هذه الجلسة.{(family && paid != null ? " سيُعاد المبلغ كاملًا." : "")}",
                $"The RAFIQ team cancelled this session.{(family && paid != null ? " The full price will be returned." : "")}",
                "المواعيد", "Appointments", family ? "/Parent/Bookings" : "/Specialist/SpecialistBookings", null, false,
                (new("With", "مع"), new((family ? doctor : parent) ?? "", (family ? doctor : parent) ?? "")), (new("When", "الموعد"), new(when, whenAr)), (new("Reason", "السبب"), new(reason, reason)));
        }
        return (true, paid == null ? new("The session is cancelled. The family has a notice.", "أُلغيت الجلسة، ووصل إشعار للعائلة.")
            : new($"The session is cancelled. {Words.Money(paid.Amount).English} now waits in Finance to be returned.", $"أُلغيت الجلسة. {Words.Money(paid.Amount).Arabic} بانتظار إعادتها، في صفحة المالية."));
    }

    public async Task<Result> AdminSaveAsync(ApplicationUser admin, JsonObject input)
    {
        if (!await db.Bookings.AnyAsync(b => b.ClientId == Str(input, "id"))) return Result.NotFound;
        var sent = input["sessionPayment"] as JsonObject;
        if (Str(sent ?? [], "status") == "refunded") await RefundAsync(admin, [Str(input, "id")!]);
        return Result.Ok;
    }

    /// <summary>
    /// Records the full price of cancelled sessions, already sent back to the family by an administrator.
    /// Sessions that are not waiting for it are left as they are. Returns how many were recorded, and their sum. (Specialists: PayoutService.)
    /// </summary>
    public async Task<(int Count, decimal Sum)> RefundAsync(ApplicationUser admin, IReadOnlyCollection<string> clientIds)
    {
        var (count, sum, now) = (0, 0m, DateTime.UtcNow);
        foreach (var b in await Query().Where(x => clientIds.Contains(x.ClientId)).ToListAsync())
        {
            if (PaymentOf(b) is not { } p) continue;
            if (p.Status != "refund_pending") continue;
            p.Status = "refunded"; p.PayoutStatus = "void"; p.RefundedAt = now;
            db.AdminActions.Add(new AdminAction
            {
                UserId = admin.Id, TargetUserId = p.UserId, ActionType = "payment-refunded", Reason = b.ClientId, CreatedAt = now,
                DetailsJson = new JsonObject { ["bookingId"] = b.ClientId, ["amount"] = p.Amount }.ToJsonString()
            });
            count++;
            sum += p.Amount;
        }
        if (count > 0) await db.SaveChangesAsync();
        return (count, sum);
    }
}
