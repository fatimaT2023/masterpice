using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>
/// Likes and comments under a post (Views/Shared/_PostTalk.cshtml). Every button is an ordinary form. shared/post-talk.js asks for
/// the changed part only, so the page stays where it is; without it the page simply opens again.
/// </summary>
[Authorize(Roles = AppRoles.Parent + "," + AppRoles.Specialist)]
[AutoValidateAntiforgeryToken]
public class PostTalkController(PostTalkService talk, SpecialistPostService posts, UserManager<ApplicationUser> users) : Controller
{
    [HttpPost]
    public async Task<IActionResult> React(string? post, string? comment, string? kind)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        return await talk.ReactAsync(me, post, comment, kind) ? await AgainAsync(me, post) : NotFound();
    }

    [HttpPost]
    public async Task<IActionResult> Write(CommentInput form)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        return await AgainAsync(me, form.Post, await talk.WriteAsync(me, form), form);
    }

    [HttpPost]
    public async Task<IActionResult> Remove(string? post, string? comment)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        return await talk.RemoveAsync(me, comment) ? await AgainAsync(me, post) : NotFound();
    }

    private async Task<IActionResult> AgainAsync(ApplicationUser me, string? post, Words? problem = null, CommentInput? form = null)
    {
        if (await talk.OneAsync(me, post) is not { } now) return NotFound();
        if (Request.Headers.XRequestedWith == "fetch")
            return PartialView("_PostTalk", problem == null ? now : now with { Problem = problem, Typed = form?.Text, TypedUnder = form?.Under });
        if (problem != null) (TempData["NoteEnglish"], TempData["NoteArabic"], TempData["NoteProblem"]) = (problem.English, problem.Arabic, true);
        return now.Parent ? Redirect($"/Parent/SpecialistProfile?specialist={Uri.EscapeDataString(await posts.OwnerOfAsync(post))}#talk-{now.Post}") : Redirect("/Specialist/Posts#talk-" + now.Post);
    }
}
