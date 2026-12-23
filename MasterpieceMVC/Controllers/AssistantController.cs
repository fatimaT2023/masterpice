using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// The assistant window of the admin and specialist pages (shared/staff-assistant.js, StaffAssistantService).
// Normal MVC actions with the anti-forgery token. Nothing here changes platform data: a confirmed card is posted
// to the action that the normal page uses.
[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Specialist)]
[Route("assistant")]
public class AssistantController(StaffAssistantService assistant, UserManager<ApplicationUser> userManager) : Controller
{
    private async Task<ApplicationUser?> MeAsync() =>
        await userManager.GetUserAsync(User) is { Status: not "inactive" } me ? me : null;

    [HttpPost("ask")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ask([FromForm] string? question, [FromForm] string? intent, [FromForm] string? lang, CancellationToken ct)
    {
        if (await MeAsync() is not { } me) return Unauthorized();
        var a = await assistant.AskAsync(me, User.IsInRole(AppRoles.Admin), question, intent, lang, ct);
        return a.Status == 200 ? Json(new { a.Text, a.Cards, a.Links, a.Source }) : StatusCode(a.Status, a.Text);
    }

    [HttpGet("history")]
    public async Task<IActionResult> History() =>
        await MeAsync() is { } me ? Json(await assistant.HistoryAsync(me)) : Unauthorized();

    [HttpPost("note")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Note([FromForm] string? text)
    {
        if (await MeAsync() is not { } me) return Unauthorized();
        await assistant.NoteAsync(me, text);
        return Ok();
    }

    [HttpPost("clear")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear()
    {
        if (await MeAsync() is not { } me) return Unauthorized();
        await assistant.ClearAsync(me);
        return Ok();
    }
}
