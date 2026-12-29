using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

// The pages open at /Controller/Action (the default route in Program.cs).
public class PublicController(MasterpieceMVC.Data.ApplicationDbContext db, UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn, FamilyService families) : Controller
{
    [HttpGet]
    public IActionResult About() => View();

    // ---------- a parent is invited to follow a child ----------

    /// <summary>The page of the link in the invitation e-mail. It opens before signing in too.</summary>
    [HttpGet]
    public async Task<IActionResult> CaregiverInvitation(string? invite) =>
        View(new InvitationPage(await families.InvitationsAsync(invite), await users.GetUserAsync(User), User.IsInRole(AppRoles.Parent)));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnswerInvitation(string? invite, bool accept)
    {
        var me = await users.GetUserAsync(User);
        var page = new InvitationPage(await families.InvitationsAsync(invite), me, User.IsInRole(AppRoles.Parent));
        if (page.State != InvitationState.Answer) return RedirectToAction(nameof(CaregiverInvitation), new { invite });
        foreach (var i in page.Waiting) await families.AnswerInvitationAsync(i, me!, accept);
        await db.SaveChangesAsync();
        // InvitedChild opens the family's home page on the child of the invitation.
        return accept ? RedirectToAction("InvitedChild", "Parent", new { invite }) : RedirectToAction(nameof(CaregiverInvitation), new { invite });
    }

    /// <summary>Someone else is signed in on this device: sign out, then come back to the invitation with the right account.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SwitchForInvitation(string? invite, bool register)
    {
        await signIn.SignOutAsync();
        return register
            ? RedirectToAction("Register", "Account", new { role = "parent", invite })
            : RedirectToAction("Login", "Account", new { returnUrl = Url.Action(nameof(CaregiverInvitation), new { invite }) });
    }

    // Parents and approved specialists read the Help Center inside their own pages, with their own menu.
    [HttpGet]
    public async Task<IActionResult> HelpCenter()
    {
        if (User.IsInRole(AppRoles.Parent)) return Redirect("/Parent/HelpCenter" + Request.QueryString);
        if (User.IsInRole(AppRoles.Specialist))
        {
            var me = users.GetUserId(User);
            if (await db.Specialists.AnyAsync(s => s.UserId == me && s.VerificationStatus == "approved")) return Redirect("/Specialist/HelpCenter" + Request.QueryString);
        }
        return View();
    }

    [HttpGet]
    public IActionResult Index() => View();

}
