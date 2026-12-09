using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

// Existing .html URLs are MVC routes, not static HTML files.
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
                context.Result = Redirect("/specialist/specialist-onboarding.html");
                return;
            }
        }
        await next();
    }

    [HttpGet("/specialist/availability.html")]
    public IActionResult Availability() => View();

    [HttpGet("/specialist/booking-details.html")]
    public IActionResult BookingDetails() => View();

    [HttpGet("/specialist/clients.html")]
    public IActionResult Clients() => View();

    [HttpGet("/specialist/consultation.html")]
    public IActionResult Consultation() => View();

    [HttpGet("/specialist/earnings.html")]
    public IActionResult Earnings() => View();

    [HttpGet("/specialist/follow-up.html")]
    public IActionResult FollowUp() => View();

    [HttpGet("/specialist/messages.html")]
    public IActionResult Messages() => View();

    [HttpGet("/specialist/profile.html")]
    public IActionResult Profile() => View();

    [HttpGet("/specialist/report-form.html")]
    public IActionResult ReportForm() => View();

    [HttpGet("/specialist/schedule.html")]
    public IActionResult Schedule() => View();

    [HttpGet("/specialist/specialist-bookings.html")]
    public IActionResult SpecialistBookings() => View();

    [HttpGet("/specialist/specialist-dashboard.html")]
    public IActionResult SpecialistDashboard() => View();

    [HttpGet("/specialist/specialist-onboarding.html")]
    public IActionResult SpecialistOnboarding() => View();

    [HttpGet("/specialist/specialist-settings.html")]
    public IActionResult SpecialistSettings() => View();

}
