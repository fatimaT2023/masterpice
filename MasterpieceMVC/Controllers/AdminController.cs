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
public class AdminController(AdminDeskService desk, AdminPeopleService people, AdminPlatformService platform, BookingService bookings, SupportService support, AdminContentService content, ContentLibraryService library, PayoutService payouts, TeamTalkService talk, OwnAccountService account, UserManager<ApplicationUser> users) : Controller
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
    public async Task<IActionResult> ReplyTicket(string? id, string? text, bool solve = false)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await support.ReplyAsync(me, "admin", id, text, asAdmin: true);
        if (result.Status == 200)
        {
            var closed = solve && (await support.StatusAsync(id, "resolved")).Status == 200;
            Say(closed ? "Your reply is sent and the request is solved." : "Your reply is sent.", closed ? "أُرسل ردّك وصار الطلب محلولًا." : "أُرسل ردّك.");
        }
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
    public async Task<IActionResult> UserAccount(string? id, string? open)
    {
        if (await desk.AccountAsync(id) is not { } account) return Lost();
        ViewData["Open"] = TempData["Open"] as string ?? open;
        ViewData["Keeps"] = await people.KeepsAsync(account.Person.Id);
        return View(account);
    }

    [HttpGet]
    public async Task<IActionResult> UserFamily(string? id) => await desk.FamilyAsync(id) is { } family ? View(family) : Lost();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAccount(string? id, string? status, string? reason, Dictionary<string, string>? caregivers, Dictionary<string, string>? payers)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await people.SetAccountAsync(me, id, status, reason, caregivers, payers);
        Say(result);
        if (!result.Ok) TempData["Open"] = "stop";
        return RedirectToAction(nameof(UserAccount), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendPasswordLink(string? id)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await people.SendPasswordLinkAsync(me, id);
        Say(result);
        if (!result.Ok) TempData["Open"] = "password";
        return RedirectToAction(nameof(UserAccount), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> WriteEmail(string? id, string? subject, string? text)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await people.WriteAsync(me, id, subject, text);
        Say(result);
        // What was written comes back when the message could not leave.
        if (!result.Ok) { TempData["Open"] = "write"; TempData["Subject"] = subject is { Length: > 120 } ? subject[..120] : subject; TempData["Text"] = text is { Length: > 1000 } ? text[..1000] : text; }
        return RedirectToAction(nameof(UserAccount), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAccount(string? id, string? email, string? reason)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await people.DeleteAccountAsync(me, id, email, reason);
        Say(result);
        if (result.Status != 400) return RedirectToAction(nameof(UsersManagement));
        TempData["Open"] = "delete";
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
    public async Task<IActionResult> Invite(string? role, string? list, string[]? pick)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        // "pick" are the people ticked on the review page.
        Say(await people.InviteAsync(me, role, string.Join('\n', [list ?? "", .. (pick ?? []).Select(p => (p ?? "").ReplaceLineEndings(" "))])));
        return RedirectToAction(nameof(UsersManagement));
    }

    // The people typed in and those of the Excel file, checked and shown before any email leaves. The file is not kept.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> InviteReview(string? role, string? list, IFormFile? file)
    {
        IActionResult Back(Words why) { Say(why.English, why.Arabic, true); return RedirectToAction(nameof(UsersManagement)); }
        if (file is { Length: > InviteSheet.MostBytes }) return Back(new("The file is too big. The limit is 2 MB.", "الملف كبير. الحد الأقصى 2 ميغابايت."));
        if (file is { Length: > 0 })
        {
            await using var stream = file.OpenReadStream();
            var (lines, problem) = InviteSheet.Read(stream);
            if (problem != null) return Back(problem);
            list = string.Join('\n', [.. lines, list ?? ""]);
        }
        var found = await people.CheckInvitesAsync(list);
        if (found.Count == 0) return Back(new("Choose an Excel file, or write at least one email.", "اختر ملف Excel، أو اكتب بريدًا واحدًا على الأقل."));
        return View(new InviteReviewModel(role == "specialist" ? "specialist" : "parent", file?.Length > 0 ? Path.GetFileName(file.FileName) : null, found));
    }

    [HttpGet, ActionName("InviteReview")]
    public IActionResult InviteReviewAgain() => RedirectToAction(nameof(UsersManagement));

    [HttpGet]
    public IActionResult InviteTemplate() => File(InviteSheet.Template(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "rafiq-invitations.xlsx");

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

    // A post that should not be on a profile is hidden with a reason, and can come back.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPost(string? id, string? post, bool hide, string? reason, [FromServices] SpecialistPostService posts)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await posts.SetHiddenAsync(me, post, hide, reason);
        Say(result.English, result.Arabic, !result.Ok);
        return RedirectToAction(nameof(SpecialistRecord), "Admin", new { id }, "posts");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveCover(string? id, [FromServices] SpecialistLookService looks)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await looks.RemoveCoverAsync(me, id);
        Say(result.English, result.Arabic, !result.Ok);
        return RedirectToAction(nameof(SpecialistRecord), "Admin", new { id }, "posts");
    }

    // ---------------- comments under posts ----------------

    [HttpGet]
    public async Task<IActionResult> Comments(string? view, string? q, [FromServices] PostTalkService talk) => View(await talk.ListAsync(view, q));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetComment(string? id, bool hide, string? reason, string? view, [FromServices] PostTalkService talk)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await talk.DecideAsync(me, id, hide, reason);
        Say(result.English, result.Arabic, !result.Ok);
        return RedirectToAction(nameof(Comments), new { view });
    }

    // ---------------- sessions ----------------

    [HttpGet]
    public async Task<IActionResult> BookingsManagement(string? view, string? q, bool all = false) => View(await platform.VisitsAsync(view, q, all));

    [HttpGet]
    public async Task<IActionResult> BookingRecord(string? id, string? open)
    {
        ViewData["Open"] = TempData["Open"] as string ?? open;
        return await platform.VisitAsync(id) is { } visit ? View(visit) : Lost(nameof(BookingsManagement));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelSession(string? id, string? reason)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var (ok, text) = await bookings.AdminCancelAsync(me, id, reason);
        Say(text.English, text.Arabic, !ok);
        if (!ok) TempData["Open"] = "cancel";
        return RedirectToAction(nameof(BookingRecord), new { id });
    }

    // ---------------- money ----------------

    [HttpGet]
    public async Task<IActionResult> BillingManagement(string? view, string? q, string? period, DateOnly? from, DateOnly? to, bool all = false) =>
        View(await platform.FinanceAsync(view, q, Period.Read(period, from, to, "month"), all));

    // The refund is sent from the bank. This only records that it was sent.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordRefund(string[]? session, string? back)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var (count, sum) = await bookings.RefundAsync(me, session ?? []);
        var money = Words.Money(sum);
        if (count == 0) Say("This was already recorded, or it changed. Check the list.", "سُجّل هذا من قبل أو تغيّر. راجع القائمة.", true);
        else Say($"The refund of {money.English} is recorded.", $"سُجّل استرجاع {money.Arabic}.");
        return back == null ? RedirectToAction(nameof(BillingManagement)) : RedirectToAction(nameof(BookingRecord), new { id = back });
    }

    // The monthly transfer to specialists (PayoutService). "what" is the button that was pressed.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Payout(string? what, string? id)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        switch (what)
        {
            case "send": Say(await payouts.SendAsync(me, id)); break;
            case "all": Say(await payouts.SendAllAsync(me)); break;
            case "outside": Say(await payouts.RecordAsync(me, id)); break;
            case "back": Say(await payouts.TakeBackAsync(id)); break;
            case "settled": Say(await payouts.SettleQuestionAsync(id)); break;
            case "close":
                var made = await payouts.PrepareAsync(early: true);
                if (made == 0) Say("There is nothing to add. This month's statements were already made.", "لا شيء لإضافته. كشوف هذا الشهر جاهزة من قبل.", true);
                else Say("The statements are ready. Each specialist can check theirs now.", "الكشوف جاهزة. يمكن لكل أخصائي مراجعة كشفه الآن.");
                break;
            case "look":
                var arrived = await payouts.FollowAllAsync();
                if (arrived > 0) Say("The transfer arrived.", "وصل التحويل.");
                else if ((await payouts.AdminAsync()).Open.Any(s => s.Unclaimed)) Say("PayPal has no account with this email, so nobody can take the money. The card says what to do.", "لا يوجد حساب PayPal بهذا البريد، فلا أحد يستطيع استلام المبلغ. البطاقة توضح ما العمل.", true);
                else Say("Not yet. PayPal is still working on it.", "ليس بعد. ما زال PayPal يعمل عليه.");
                break;
            default: return BadRequest();
        }
        return RedirectToAction(nameof(BillingManagement), new { view = "todo" });
    }

    private void Say(PayoutService.Result result) => Say(result.Text.English, result.Text.Arabic, !result.Ok);

    // ---------------- messages with specialists ----------------

    [HttpGet]
    public async Task<IActionResult> TeamMessages(string? who, string? statement, bool part = false)
    {
        var model = await talk.AdminAsync(who, statement);
        // Opening a conversation reads it.
        if (model.Open is { Unread: > 0 } open) await talk.ReadAsync(open.Id, team: true);
        return part ? PartialView("_TeamTalkParts", model) : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendTeamMessage(string? who, string? id, string? text, string? statement, bool part = false)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await talk.SendAsync(me, who, true, id, text, statement);
        if (!result.Ok) Say(result);
        return RedirectToAction(nameof(TeamMessages), part ? new { who, part } : new { who });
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
    public async Task<IActionResult> ReportsAnalytics(string? period, DateOnly? from, DateOnly? to, string? show) => View(await platform.ReportsAsync(Period.Read(period, from, to, "month"), show));

    // ---------------- what families see ----------------

    [HttpGet]
    public async Task<IActionResult> ContentManagement(string? view, int? age, string? q) => View(await library.LibraryAsync(view, age, q));

    /// <summary>The form of one skill, play idea or vaccine. Without a key it adds a new one for this age.</summary>
    [HttpGet]
    public async Task<IActionResult> ContentForm(string? kind, string? key, int? age) =>
        await library.FormAsync(kind, key, age) is { } form ? View(form) : Lost(nameof(ContentManagement));

    // When something is missing the form opens again with everything that was typed.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveContent(ContentInput input)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var before = await library.FormAsync(input.Kind, input.Key, null);
        var result = await library.SaveAsync(me, input);
        Say(result);
        return result.Ok || before == null ? ToAge(input.From) : View(nameof(ContentForm), before with { Input = input });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreContent(string? kind, string? key, int? age)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await library.RestoreAsync(me, kind, key));
        return ToAge(age);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetContent(string? kind, string? key, bool on, int? age, string? view)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await library.SetAsync(me, kind, key, on));
        return ToAge(age, view);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteContent(string? kind, string? key, int? age)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await library.DeleteAsync(me, kind, key));
        return ToAge(age);
    }

    private RedirectToActionResult ToAge(int? age, string? view = null) => RedirectToAction(nameof(ContentManagement), new { view, age });

    // ---------------- the assistant ----------------

    [HttpGet]
    public async Task<IActionResult> AiGovernance(string? view, string? edit, string? say, [FromServices] AiAssistantService assistant, CancellationToken cancel) =>
        View(await content.AssistantAsync(view, edit, say, assistant, cancel));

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
    public async Task<IActionResult> SetTopic(int id, bool on)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await content.SetTopicAsync(me, id, on));
        return RedirectToAction(nameof(AiGovernance));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetRule(int id, bool on)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        Say(await content.SetRuleAsync(me, id, on));
        return RedirectToAction(nameof(AiGovernance), new { view = "rules" });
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
