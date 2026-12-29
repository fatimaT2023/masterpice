using System.Text.Json.Nodes;
using MasterpieceMVC.Models;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

// The pages open at /Controller/Action (the default route in Program.cs).
[Authorize(Roles = AppRoles.Specialist)]
public class SpecialistController(MasterpieceMVC.Data.ApplicationDbContext db, UserManager<MasterpieceMVC.Models.Entities.ApplicationUser> userManager,
    SpecialistDayService day, SpecialistFamilyService family, BookingService bookings, ReportService reports, MessagingService messaging,
    SpecialistPracticeService practice, SpecialistPostService posts, SpecialistLookService looks, OwnAccountService account, PayoutService payouts, TeamTalkService talk, SpecialistCalendarService calendar) : Controller
{
    // Only approved specialists may open the practice pages; everyone else stays on the sign-up page
    // (pending review, changes requested, rejected or suspended). Checked on the server for every request.
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.ActionDescriptor.RouteValues["action"] != nameof(SpecialistOnboarding))
        {
            var userId = userManager.GetUserId(User);
            var approved = await db.Specialists.AnyAsync(s => s.UserId == userId && s.VerificationStatus == "approved");
            if (!approved)
            {
                context.Result = Redirect("/Specialist/SpecialistOnboarding");
                return;
            }
        }
        await next();
    }

    [HttpGet]
    public IActionResult HelpCenter() => View();

    [HttpGet]
    public async Task<IActionResult> Availability() => View(await practice.HoursAsync(await MeAsync()));

    [HttpGet]
    public Task<IActionResult> BookingDetails(string? booking) => SessionAsync(booking, "details");

    [HttpGet]
    public async Task<IActionResult> Clients(string? filter, string? q) => View(await family.PastAsync(await MeAsync(), filter, q));

    [HttpGet]
    public Task<IActionResult> Consultation(string? booking) => SessionAsync(booking, "notes");

    [HttpGet]
    public async Task<IActionResult> Earnings(string? filter, string? q, bool all = false) => View(await practice.EarningsAsync(await MeAsync(), filter, q, all));

    // The monthly statement: approve it, and where its money goes.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveStatement(string? id)
    {
        var result = await payouts.ApproveAsync(await MeAsync(), id);
        Say(result.Text.English, result.Text.Arabic, !result.Ok);
        return RedirectToAction(nameof(Earnings));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePayPal(string? address)
    {
        var result = await payouts.SaveEmailAsync(await MeAsync(), address);
        Say(result.Text.English, result.Text.Arabic, !result.Ok);
        return RedirectToAction(nameof(Earnings));
    }

    [HttpGet]
    public async Task<IActionResult> TeamMessages(string? statement, bool part = false)
    {
        var me = await MeAsync();
        var model = await talk.MineAsync(me, statement);
        if (model.Open is { Unread: > 0 }) await talk.ReadAsync(me.ClientId, team: false);
        return part ? PartialView("_TeamTalkParts", model) : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendTeamMessage(string? id, string? text, string? statement, bool part = false)
    {
        var me = await MeAsync();
        var result = await talk.SendAsync(me.User, me.ClientId, false, id, text, statement);
        if (!result.Ok) Say(result.Text.English, result.Text.Arabic, true);
        return RedirectToAction(nameof(TeamMessages), part ? new { part } : null);
    }

    [HttpGet]
    public async Task<IActionResult> FollowUp(string? tab, [FromQuery(Name = "case")] string? thread) => View(await family.FollowUpAsync(await MeAsync(), tab, thread));

    [HttpGet]
    public async Task<IActionResult> Messages(string? thread, string? booking, bool part = false)
    {
        var me = await MeAsync();
        var model = await family.MessagesAsync(me, thread, booking, about: !part);
        // Opening a conversation reads it.
        if (model.Open is { Unread: > 0 }) await messaging.MarkReadAsync(me.User, me, model.Open.Id);
        // "part": only the list and the conversation, for the page that is already open (specialist-messages.js).
        return part ? PartialView("_MessagesParts", model) : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Posts(string? edit) => View(await posts.PageAsync(await MeAsync(), edit));

    [HttpGet]
    public async Task<IActionResult> ProfileLook() => View(await looks.PageAsync(await MeAsync()));

    [HttpGet]
    public async Task<IActionResult> Profile() => View(await practice.ProfileAsync(await MeAsync()));

    [HttpGet]
    public Task<IActionResult> ReportForm(string? booking, bool preview = false) => SessionAsync(booking, "report", preview);

    /// <summary>The three pages of one appointment. Without an appointment, or too early for that page, another page opens.</summary>
    private async Task<IActionResult> SessionAsync(string? booking, string step, bool preview = false)
    {
        var page = await family.SessionAsync(await MeAsync(), booking, step, preview);
        if (page == null)
        {
            if (!string.IsNullOrEmpty(booking)) Say("This appointment was not found.", "لم نجد هذا الموعد.", true);
            return step == "report" ? RedirectToAction(nameof(Clients), new { filter = "due" }) : RedirectToAction(nameof(SpecialistBookings));
        }
        return step == "notes" && !page.CanTakeNotes || step == "report" && !page.CanReport ? RedirectToAction(nameof(BookingDetails), new { booking }) : View(page);
    }

    // The appointment as a calendar file, with a reminder 15 minutes before.
    [HttpGet]
    public async Task<IActionResult> CalendarFile(string? booking)
    {
        var page = await family.SessionAsync(await MeAsync(), booking, "calendar");
        if (page == null) return NotFound();
        var s = page.Session;
        string[] lines =
        [
            "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//RAFIQ//Appointments//EN", "BEGIN:VEVENT", "UID:" + s.Id + "@rafiq.local", $"DTSTAMP:{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}",
            $"DTSTART:{s.Start:yyyyMMdd'T'HHmmss}", $"DTEND:{s.End:yyyyMMdd'T'HHmmss}", "SUMMARY:RAFIQ session", "LOCATION:" + (s.Online ? "RAFIQ video room" : "Your practice"),
            "BEGIN:VALARM", "TRIGGER:-PT15M", "ACTION:DISPLAY", "DESCRIPTION:RAFIQ session", "END:VALARM", "END:VEVENT", "END:VCALENDAR", ""
        ];
        return File(System.Text.Encoding.UTF8.GetBytes(string.Join("\r\n", lines)), "text/calendar", "rafiq-session.ics");
    }

    // The month as a tear-off calendar; with "week", that week hour by hour.
    // "part": only the calendar, for the page that is already open (specialist-calendar.js).
    [HttpGet]
    public async Task<IActionResult> Schedule(string? week, string? month, [FromQuery(Name = "day")] string? open, bool pin = false, bool part = false)
    {
        var me = await MeAsync();
        if (week == null)
        {
            var page = await calendar.MonthAsync(me, month, open, pin);
            return part ? PartialView("_Calendar", page) : View("ScheduleMonth", page);
        }
        // An address with a wrong or far date opens this week.
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (!BookingService.TryDate(week, out var date) || Math.Abs(date.DayNumber - today.DayNumber) > 1000) date = today;
        return View(await day.ScheduleAsync(me, date));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDayNote([FromForm(Name = "day")] string? date, string? text, string? colour, bool remove = false, bool part = false)
    {
        var me = await MeAsync();
        var saved = await calendar.SaveNoteAsync(me, date, remove ? "" : text, colour);
        if (part) return saved ? PartialView("_Calendar", await calendar.MonthAsync(me, date?[..7], null, false)) : BadRequest();
        if (!saved) Say("The note was not saved. Keep it short and try again.", "لم تُحفظ الملاحظة. اختصرها وحاول مجددًا.", true);
        return RedirectToAction(nameof(Schedule), new { month = date is { Length: >= 7 } ? date[..7] : null });
    }

    [HttpGet]
    public async Task<IActionResult> SpecialistBookings(string? filter, string? q, bool all = false) =>
        View(await day.BookingsAsync(await MeAsync(), filter, q, all));

    [HttpGet]
    public async Task<IActionResult> SpecialistDashboard() => View(await day.DashboardAsync(await MeAsync()));

    [HttpGet]
    public IActionResult SpecialistOnboarding() => View();

    [HttpGet]
    public async Task<IActionResult> SpecialistSettings()
    {
        var me = await MeAsync();
        return View(new SettingsModel(me, SpecialistPracticeService.NoticesOf(me)));
    }

    // ---------------- My practice ----------------
    // When something is missing the same page opens again with everything that was typed.

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileInput form)
    {
        var me = await MeAsync();
        var result = Say(await practice.SaveProfileAsync(me, form));
        return result.Ok ? RedirectToAction(nameof(Profile)) : View(await practice.ProfileAsync(me, form));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Posts(PostInput form)
    {
        var me = await MeAsync();
        var result = Say(await posts.SaveAsync(me, form));
        return result.Ok ? RedirectToAction(nameof(Posts)) : View(await posts.PageAsync(me, null, form));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProfileLook(LookInput form)
    {
        var me = await MeAsync();
        var result = Say(await looks.SaveAsync(me, form));
        return result.Ok ? RedirectToAction(nameof(ProfileLook)) : View(await looks.PageAsync(me, form));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePost(string? id)
    {
        Say(await posts.DeleteAsync(await MeAsync(), id));
        return RedirectToAction(nameof(Posts));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Availability(HoursInput form)
    {
        var me = await MeAsync();
        if (form.Days.Length != 7) return RedirectToAction(nameof(Availability));
        var result = Say(await practice.SaveHoursAsync(me, form));
        return result.Ok ? RedirectToAction(nameof(Availability)) : View(await practice.HoursAsync(me, form));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePhone(string? phone)
    {
        Say(await practice.SavePhoneAsync(await MeAsync(), phone));
        return RedirectToAction(nameof(SpecialistSettings));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNotices(string[]? notices)
    {
        Say(await practice.SaveNoticesAsync(await MeAsync(), notices ?? []));
        return RedirectToAction(nameof(SpecialistSettings));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string? current, string? password, string? again)
    {
        var user = (await MeAsync()).User;
        var result = await account.ChangePasswordAsync(user, current, password, again);
        Say(result.English, result.Arabic, !result.Ok);
        return RedirectToAction(nameof(SpecialistSettings));
    }

    // Accept or decline a request, from the dashboard or the bookings page.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnswerRequest(string id, bool accept, string? reason, string? back)
    {
        var me = await MeAsync();
        var waiting = await db.Bookings.AnyAsync(b => b.ClientId == id && b.SpecialistId == me.SpecialistId && b.Status == BookingService.Requested);
        if (!waiting) Say("This request was already answered or cancelled.", "هذا الطلب أُجيب عنه أو أُلغي من قبل.", true);
        else
        {
            var result = await bookings.SpecialistSaveAsync(me, new JsonObject
            {
                ["id"] = id, ["status"] = accept ? BookingService.Confirmed : BookingService.Cancelled, ["declineReason"] = reason
            });
            if (result.Status != 200) Say(result.Message!, "لم يُقبل الطلب لأن وقته مضى. افتح التفاصيل واقترح وقتًا آخر.", true);
            else if (accept) Say("Accepted. The family can pay now to hold the session.", "قُبل الطلب. يمكن للعائلة الدفع الآن لتثبيت الجلسة.");
            else Say("Declined. The family can choose another time or specialist.", "اعتذرت عن الطلب. يمكن للعائلة اختيار وقت أو مختص آخر.");
        }
        if (back == nameof(BookingDetails)) return RedirectToAction(nameof(BookingDetails), new { booking = id });
        return RedirectToAction(back == nameof(SpecialistBookings) ? nameof(SpecialistBookings) : nameof(SpecialistDashboard));
    }

    // The session took place: close it, then write the report.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteSession(string id)
    {
        var me = await MeAsync();
        var result = await bookings.SpecialistSaveAsync(me, new JsonObject { ["id"] = id, ["status"] = BookingService.Completed });
        if (result.Status == 200) return RedirectToAction(nameof(ReportForm), new { booking = id });
        Say(result.Message!, "تعذّر إنهاء الجلسة. تأكد من وقتها ومن دفع العائلة.", true);
        return RedirectToAction(nameof(BookingDetails), new { booking = id });
    }

    // Another time instead of the one the family asked for. The family accepts it or cancels.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SuggestTime(string id, string? when, string? note)
    {
        var at = (when ?? "").Split('T');
        var result = await bookings.SpecialistSaveAsync(await MeAsync(), new JsonObject
        {
            ["id"] = id, ["status"] = BookingService.Proposed, ["proposal"] = new JsonObject { ["date"] = at[0], ["time"] = at.ElementAtOrDefault(1), ["note"] = note }
        });
        if (result.Status == 200) Say("Sent. The family can accept the new time or cancel.", "أُرسل الوقت الجديد. يمكن للعائلة قبوله أو الإلغاء.");
        else Say(result.Message!, "لم يُرسل الوقت. اختر وقتًا من الأوقات المتاحة.", true);
        return RedirectToAction(nameof(BookingDetails), new { booking = id });
    }

    // The private notes of a session; "finish" also closes the session and opens the report.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNotes(string id, string? notes, string? observations, string? next, bool finish = false)
    {
        static string Text(string? s) => (s ?? "").Replace("\r\n", "\n");
        var result = await bookings.SaveNotesAsync(await MeAsync(), new JsonObject { ["bookingId"] = id, ["sessionNotes"] = Text(notes), ["observations"] = Text(observations), ["nextSteps"] = Text(next) });
        if (result.Status == 200 && finish) return await CompleteSession(id);
        if (result.Status == 200) Say("Notes saved.", "حُفظت الملاحظات.");
        else Say(result.Message!, "لم تُحفظ الملاحظات. راجع طول النص وحالة الموعد.", true);
        return RedirectToAction(nameof(Consultation), new { booking = id });
    }

    /// <param name="step">draft (keep it), preview (see it as the family will) or send.</param>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveReport(string id, string step, ReportInput report)
    {
        var me = await MeAsync();
        var page = await family.SessionAsync(me, id, "report");
        if (page == null) return RedirectToAction(nameof(SpecialistBookings));
        // Sending uses the saved draft: exactly what the preview showed.
        var send = step == "send";
        if (send) report = page.Report;
        var missing = step != "draft" && new[] { report.Summary, report.Observations, report.Recommendations, report.FollowUp }.Any(string.IsNullOrWhiteSpace);
        var json = SpecialistFamilyService.ReportJson(page, report, send);
        var result = send && !missing ? await reports.SubmitAsync(me, json) : await reports.SaveDraftAsync(me, json);
        if (result.Status != 200) Say(result.Message!, "لم يُحفظ التقرير. قد يكون أُرسل من قبل، أو أن النص أطول من المسموح.", true);
        else if (missing) Say("Saved. Complete the four parts before sending.", "حُفظ. أكمل الأجزاء الأربعة قبل الإرسال.", true);
        else if (send) Say("Sent. The family can read the report now.", "أُرسل التقرير. يمكن للعائلة قراءته الآن.");
        else if (step == "draft") Say("Draft saved. Only you can see it.", "حُفظت المسودة. لا يراها غيرك.");
        return RedirectToAction(nameof(ReportForm), step == "preview" && result.Status == 200 && !missing ? new { booking = id, preview = true } : new { booking = id });
    }

    // A family asks for ongoing follow-up.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnswerFollowUp(string thread, bool accept, string? back)
    {
        var me = await MeAsync();
        var result = await messaging.ChangeConnectionAsync(me.User, me, new JsonObject { ["threadId"] = thread, ["status"] = accept ? "active" : "declined" });
        if (result.Status != 200) Say(result.Message!, "تغيّر هذا الطلب. راجع حالته الآن.", true);
        else if (accept) Say("Accepted. You can write to the family now.", "قُبلت المتابعة. يمكنك مراسلة العائلة الآن.");
        else Say("Declined. The family will see your answer.", "اعتذرت عن المتابعة. سترى العائلة ردّك.");
        return back == nameof(Messages) ? RedirectToAction(nameof(Messages), new { thread }) : RedirectToAction(nameof(FollowUp), new Dictionary<string, string?> { ["case"] = thread });
    }

    // An answer to something the family shared from the journal.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewEntry(ReviewInput review)
    {
        var me = await MeAsync();
        var result = await family.ReviewAsync(me.User, me, review);
        if (result.Status == 200) Say("Your answer was sent to the family.", "أُرسل ردّك إلى العائلة.");
        else
        {
            Say(result.Message!, "لم يُرسل الرد. ربما غيّرت العائلة التدوينة، أو أن الرد ناقص.", true);
            TempData["ReviewRecord"] = review.Record; TempData["ReviewNote"] = review.Note;
        }
        return RedirectToAction(nameof(FollowUp), new Dictionary<string, string?> { ["case"] = review.Thread });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendMessage(string thread, string id, string? text, bool part = false)
    {
        var me = await MeAsync();
        var result = await messaging.SendAsync(me.User, me, thread, new JsonObject { ["id"] = id, ["text"] = text?.Replace("\r\n", "\n") });
        if (result.Status != 200) Say(result.Message!, "لم تُرسل الرسالة. تأكد أن المتابعة مع العائلة مقبولة.", true);
        return RedirectToAction(nameof(Messages), part ? new { thread, part } : new { thread });
    }

    private Task<MasterpieceMVC.Models.Entities.Specialist> MeAsync() => day.MeAsync(userManager.GetUserId(User)!);

    private SpecialistPracticeService.Result Say(SpecialistPracticeService.Result result)
    {
        Say(result.English, result.Arabic, !result.Ok);
        return result;
    }

    // One message, shown by the next page (Views/Shared/_DayNote.cshtml).
    private void Say(string english, string arabic, bool problem = false)
    {
        TempData["NoteEnglish"] = english; TempData["NoteArabic"] = arabic; TempData["NoteProblem"] = problem;
    }
}
