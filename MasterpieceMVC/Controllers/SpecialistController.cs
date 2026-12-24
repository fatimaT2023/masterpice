using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

// The pages open at /Controller/Action (the default route in Program.cs).
[Authorize(Roles = AppRoles.Specialist)]
public class SpecialistController(MasterpieceMVC.Data.ApplicationDbContext db, UserManager<MasterpieceMVC.Models.Entities.ApplicationUser> userManager) : Controller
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
    public IActionResult Availability() => View();

    [HttpGet]
    public IActionResult BookingDetails() => View();

    [HttpGet]
    public IActionResult Clients() => View();

    [HttpGet]
    public IActionResult Consultation() => View();

    [HttpGet]
    public IActionResult Earnings() => View();

    [HttpGet]
    public IActionResult FollowUp() => View();

    [HttpGet]
    public IActionResult Messages() => View();

    [HttpGet]
    public IActionResult Profile() => View();

    [HttpGet]
    public IActionResult ReportForm() => View();

    [HttpGet]
    public IActionResult Schedule() => View();

    [HttpGet]
    public IActionResult SpecialistBookings() => View();

    [HttpGet]
    public IActionResult SpecialistDashboard() => View();

    [HttpGet]
    public IActionResult SpecialistOnboarding() => View();

    [HttpGet]
    public IActionResult SpecialistSettings() => View();

}
