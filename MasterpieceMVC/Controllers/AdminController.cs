using System.Text.Json.Nodes;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// The pages open at /Controller/Action (the default route in Program.cs).
// The pages of the day are drawn in Razor from AdminDeskService, the platform's work from AdminPlatformService; every button is a normal form.
[Authorize(Roles = AppRoles.Admin)]
public class AdminController(AdminDeskService desk, AdminPeopleService people, AdminPlatformService platform, BookingService bookings, SupportService support, AdminContentService content, OwnAccountService account, UserManager<ApplicationUser> users) : Controller
{
    // ---------------- dashboard ----------------

    [HttpGet]
    public async Task<IActionResult> AdminDashboard() => View(await desk.HomeAsync((await users.GetUserAsync(User))?.FullName ?? ""));

    // ---------------- applications of specialists ----------------

    [HttpGet]
    public async Task<IActionResult> SpecialistApprovals(string? filter, string? q, string? application) => View(await desk.ApprovalsAsync(filter, q, application));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(string? id, string? decision, string? reason, string? evidence, string[]? check)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        if (decision is not ("approved" or "needs_changes" or "rejected")) return BadRequest();
        var checklist = new JsonObject();
        foreach (var (key, _) in AdminPeopleService.Checks) checklist[key] = check?.Contains(key) == true;
        var result = await people.DecideAsync(me, id, decision, reason, checklist, evidence);
        Say(result);
        if (result.Ok) return RedirectToAction(nameof(SpecialistApprovals));
        TempData["Evidence"] = evidence;
        return RedirectToAction(nameof(SpecialistApprovals), new { application = id });
    }

    // ---------------- support ----------------

    [HttpGet]
    public async Task<IActionResult> SupportRequests(string? filter, string? q, string? ticket) => View(await desk.SupportAsync(filter, q, ticket));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReplyTicket(string? id, string? text)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await support.ReplyAsync(me, "admin", id, text, asAdmin: true);
        if (result.Status == 200) Say("Your reply is sent.", "أُرسل ردّك.");
        else
        {
            TempData["Reply"] = text;
            if (result.Status == 404) Say("This request no longer exists.", "هذا الطلب لم يعد موجودًا.", true);
            else if (string.IsNullOrWhiteSpace(text) || text.Trim().Length > 4000) Say("Write a reply of up to 4000 characters.", "اكتب ردًا لا يزيد على 4000 حرف.", true);
            else Say("This request has too many messages. Ask for a new one.", "في هذا الطلب رسائل كثيرة. اطلب فتح طلب جديد.", true);
        }
        return RedirectToAction(nameof(SupportRequests), new { ticket = id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetTicket(string? id, string? status)
    {
        var result = await support.StatusAsync(id, status);
        if (result.Status != 200) Say("This request could not be changed.", "تعذّر تغيير هذا الطلب.", true);
        else if (status == "resolved") Say("The request is marked as solved.", "صار الطلب محلولًا.");
        else Say("The request is open.", "الطلب مفتوح.");
        return RedirectToAction(nameof(SupportRequests), new { ticket = id });
    }

    // ---------------- users and families ----------------

    [HttpGet]
    public async Task<IActionResult> UsersManagement(string? view, string? q, bool all = false) => View(await desk.UsersAsync(view, q, all));

    [HttpGet]
    public async Task<IActionResult> UserAccount(string? id) => await desk.AccountAsync(id) is { } account ? View(account) : Lost();

    [HttpGet]
    public async Task<IActionResult> UserFamily(string? id) => await desk.FamilyAsync(id) is { } family ? View(family) : Lost();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAccount(string? id, string? status, string? reason, Dictionary<string, string>? caregivers, Dictionary<string, string>? payers)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await people.SetAccountAsync(me, id, status, reason, caregivers, payers);
        Say(result);
        if (!result.Ok) TempData["Open"] = true;
        return RedirectToAction(nameof(UserAccount), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCaregiver(string? family, string? child, string? to, string? reason)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await people.SetCaregiverAsync(me, child, to, reason));
        return RedirectToAction(nameof(UserFamily), new { id = family });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AskPayer(string? family, string? to, string? reason)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await people.AskPayerAsync(me, family, to, reason));
        return RedirectToAction(nameof(UserFamily), new { id = family });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> InviteParent(string? name, string? email)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await people.InviteAsync(me, name, email));
        return RedirectToAction(nameof(UsersManagement));
    }

    // ---------------- the specialists' team ----------------

    [HttpGet]
    public async Task<IActionResult> SpecialistsManagement(string? view, string? q) => View(await platform.TeamAsync(view, q));

    [HttpGet]
    public async Task<IActionResult> SpecialistRecord(string? id) => await platform.TeamMemberAsync(id) is { } member ? View(member) : Lost(nameof(SpecialistsManagement));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetSpecialist(string? id, string? status, string? reason)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        // From this page a member of the team only stops or comes back. New applications are decided on the approvals page.
        if (await platform.TeamMemberAsync(id) is not { } member) return Lost(nameof(SpecialistsManagement));
        if (status != (member.Row.Working ? "suspended" : "approved")) return RedirectToAction(nameof(SpecialistRecord), new { id });
        var result = await people.DecideAsync(me, id, status, reason, null, null);
        Say(result);
        if (!result.Ok) TempData["Open"] = true;
        return RedirectToAction(nameof(SpecialistRecord), new { id });
    }

    // ---------------- sessions ----------------

    [HttpGet]
    public async Task<IActionResult> BookingsManagement(string? view, string? q, bool all = false) => View(await platform.VisitsAsync(view, q, all));

    [HttpGet]
    public async Task<IActionResult> BookingRecord(string? id) => await platform.VisitAsync(id) is { } visit ? View(visit) : Lost(nameof(BookingsManagement));

    // ---------------- money ----------------

    [HttpGet]
    public async Task<IActionResult> BillingManagement(string? view, string? q, string? period, DateOnly? from, DateOnly? to, bool all = false) =>
        View(await platform.FinanceAsync(view, q, Period.Read(period, from, to, "month"), all));

    // The money is sent from the bank. These two only record that it was sent.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordTransfer(string[]? session, string? back) => await SettleAsync(session, false, back);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordRefund(string[]? session, string? back) => await SettleAsync(session, true, back);

    private async Task<IActionResult> SettleAsync(string[]? sessions, bool refund, string? back)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var (count, sum) = await bookings.SettleAsync(me, sessions ?? [], refund);
        var money = Words.Money(sum);
        if (count == 0) Say("This was already recorded, or it changed. Check the list.", "سُجّل هذا من قبل أو تغيّر. راجع القائمة.", true);
        else if (refund) Say($"The refund of {money.English} is recorded.", $"سُجّل استرجاع {money.Arabic}.");
        else Say($"The transfer of {money.English} is recorded. The specialist sees it in Earnings.", $"سُجّل تحويل {money.Arabic}. يراه الأخصائي في صفحة الأرباح.");
        return back == null ? RedirectToAction(nameof(BillingManagement)) : RedirectToAction(nameof(BookingRecord), new { id = back });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCommission(string? rate)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await platform.SetCommissionAsync(me, rate));
        return RedirectToAction(nameof(BillingManagement));
    }

    // ---------------- numbers over time ----------------

    [HttpGet]
    public async Task<IActionResult> ReportsAnalytics(string? period, DateOnly? from, DateOnly? to) => View(await platform.ReportsAsync(Period.Read(period, from, to, "month")));

    // ---------------- what families see ----------------

    [HttpGet]
    public async Task<IActionResult> ContentManagement(string? view, int? age, string? q) => View(await content.LibraryAsync(view, age, q));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSkill(string? key, string? english, string? arabic, int age, bool original = false)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await content.SaveSkillAsync(me, key, english, arabic, original));
        return RedirectToAction(nameof(ContentManagement), new { view = "skills", age });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPlay(string? key, bool pause, int age)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await content.SetPlayAsync(me, key, pause));
        return RedirectToAction(nameof(ContentManagement), new { view = "play", age });
    }

    // ---------------- the assistant ----------------

    [HttpGet]
    public async Task<IActionResult> AiGovernance(string? view, string? edit, string? say, [FromServices] AiAssistantService assistant) =>
        View(await content.AssistantAsync(view, edit, say, assistant));

    // When something is missing the form opens again with everything that was typed.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTopic(int? id, string? title, string? text, string? audience, bool on, [FromServices] AiAssistantService assistant)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await content.SaveTopicAsync(me, id, title, text, audience, on);
        Say(result);
        if (result.Ok || result.Status == 404) return RedirectToAction(nameof(AiGovernance));
        var page = await content.AssistantAsync("topics", id?.ToString() ?? "new", null, assistant);
        return View(nameof(AiGovernance), page with { Topic = new(id ?? 0, title ?? "", text ?? "", audience ?? "parents", on, DateTime.UtcNow) });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRule(int? id, string? title, string? words, string? response, string? level, bool on, [FromServices] AiAssistantService assistant)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await content.SaveRuleAsync(me, id, title, words, response, level, on);
        Say(result);
        if (result.Ok || result.Status == 404) return RedirectToAction(nameof(AiGovernance), new { view = "rules" });
        var page = await content.AssistantAsync("rules", id?.ToString() ?? "new", null, assistant);
        return View(nameof(AiGovernance), page with { Rule = new(id ?? 0, title ?? "", AdminContentService.Terms(words), response ?? "", level ?? "professional", on) });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTopic(int id)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await content.DeleteTopicAsync(me, id));
        return RedirectToAction(nameof(AiGovernance));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRule(int id)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await content.DeleteRuleAsync(me, id));
        return RedirectToAction(nameof(AiGovernance), new { view = "rules" });
    }

    // ---------------- the look of the site ----------------

    [HttpGet]
    public IActionResult Appearance() => View(SiteColours.Current);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetColours(string? key)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await content.SetColoursAsync(me, key));
        return RedirectToAction(nameof(Appearance));
    }

    // ---------------- settings ----------------

    [HttpGet]
    public async Task<IActionResult> AdminSettings()
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        ViewData["Contact"] = await content.ContactAsync();
        return View(me);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAccount(string? name, string? phone)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await account.SaveAsync(me, name, phone));
        return RedirectToAction(nameof(AdminSettings));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string? current, string? password, string? again)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await account.ChangePasswordAsync(me, current, password, again));
        return RedirectToAction(nameof(AdminSettings));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveContact(string? email)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await content.SetContactAsync(me, email));
        return RedirectToAction(nameof(AdminSettings));
    }

    private RedirectToActionResult Lost(string list = nameof(UsersManagement))
    {
        Say("This page no longer exists. Choose from the list.", "هذه الصفحة لم تعد موجودة. اختر من القائمة.", true);
        return RedirectToAction(list);
    }

    // One message, shown by the next page (Views/Shared/_DayNote.cshtml).
    private void Say(OwnAccountService.Result r) => Say(r.English, r.Arabic, !r.Ok);
    private void Say(AdminPeopleService.Result r) => Say(r.English, r.Arabic, !r.Ok);
    private void Say(string english, string arabic, bool problem = false)
    {
        TempData["NoteEnglish"] = english; TempData["NoteArabic"] = arabic; TempData["NoteProblem"] = problem;
    }
}
