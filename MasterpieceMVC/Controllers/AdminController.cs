using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// Existing .html URLs are MVC routes, not static HTML files.
[Authorize(Roles = AppRoles.Admin)]
public class AdminController : Controller
{
    [HttpGet("/admin/admin-dashboard.html")]
    public IActionResult AdminDashboard() => View();

    [HttpGet("/admin/admin-settings.html")]
    public IActionResult AdminSettings() => View();

    [HttpGet("/admin/ai-governance.html")]
    public IActionResult AiGovernance() => View();

    [HttpGet("/admin/appearance.html")]
    public IActionResult Appearance() => View();

    [HttpGet("/admin/billing-management.html")]
    public IActionResult BillingManagement() => View();

    [HttpGet("/admin/bookings-management.html")]
    public IActionResult BookingsManagement() => View();

    [HttpGet("/admin/content-management.html")]
    public IActionResult ContentManagement() => View();

    [HttpGet("/admin/reports-analytics.html")]
    public IActionResult ReportsAnalytics() => View();

    [HttpGet("/admin/specialist-approvals.html")]
    public IActionResult SpecialistApprovals() => View();

    [HttpGet("/admin/specialists-management.html")]
    public IActionResult SpecialistsManagement() => View();

    [HttpGet("/admin/support-requests.html")]
    public IActionResult SupportRequests() => View();

    [HttpGet("/admin/users-management.html")]
    public IActionResult UsersManagement() => View();

}
