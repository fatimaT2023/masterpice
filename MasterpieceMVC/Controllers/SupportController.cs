using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// Help-center requests (shared/support-api.js). Normal MVC actions called with fetch: the list is a GET,
// every change is a form POST with the anti-forgery token. Signed-out visitors get 401 (the page then
// points them to sign in or to WhatsApp) instead of a redirect to the login page.
[Route("support/tickets")]
public class SupportController(SupportService support, UserManager<ApplicationUser> userManager) : Controller
{
    private async Task<(ApplicationUser? me, string role)> MeAsync()
    {
        if (User.Identity?.IsAuthenticated != true) return (null, "guest");
        var me = await userManager.GetUserAsync(User);
        if (me == null || me.Status == "inactive") return (null, "guest");
        var role = User.IsInRole(AppRoles.Admin) ? "admin" : User.IsInRole(AppRoles.Specialist) ? "specialist" : "parent";
        return (me, role);
    }

    private IActionResult Reply(SupportService.Result r) =>
        r.Status == 200 ? Json(r.Ticket) : StatusCode(r.Status, r.Message);

    [HttpGet("")]
    public async Task<IActionResult> List([FromQuery] bool admin = false)
    {
        var (me, role) = await MeAsync();
        if (me == null) return Unauthorized();
        if (admin && role != "admin") return StatusCode(403, "Not allowed.");
        return Content((await support.ListAsync(admin ? null : me.Id)).ToJsonString(), "application/json");
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromForm] string? name, [FromForm] string? email, [FromForm] string? category,
        [FromForm] string? subject, [FromForm] string? message)
    {
        var (me, role) = await MeAsync();
        if (me == null) return Unauthorized();
        if (role == "admin") return BadRequest("Administrators answer requests from the Support Requests page.");
        return Reply(await support.CreateAsync(me, role, name, email, category, subject, message));
    }

    [HttpPost("reply")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReply([FromForm] string? id, [FromForm] string? body, [FromForm] bool admin = false)
    {
        var (me, role) = await MeAsync();
        if (me == null) return Unauthorized();
        if (admin && role != "admin") return StatusCode(403, "Not allowed.");
        return Reply(await support.ReplyAsync(me, role, id, body, admin));
    }

    [HttpPost("status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Status([FromForm] string? id, [FromForm] string? status)
    {
        var (me, role) = await MeAsync();
        if (me == null) return Unauthorized();
        if (role != "admin") return StatusCode(403, "Not allowed.");
        return Reply(await support.StatusAsync(id, status));
    }
}
