using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// The pages open at /Controller/Action (the default route in Program.cs).
[Authorize(Roles = AppRoles.Admin)]
public class AdminController : Controller
{
    [HttpGet]
    public IActionResult AdminDashboard() => View();

    [HttpGet]
    public IActionResult AdminSettings() => View();

    [HttpGet]
    public IActionResult AiGovernance() => View();

    [HttpGet]
    public IActionResult Appearance() => View();

    [HttpGet]
    public IActionResult BillingManagement() => View();

    [HttpGet]
    public IActionResult BookingsManagement() => View();

    [HttpGet]
    public IActionResult ContentManagement() => View();

    [HttpGet]
    public IActionResult ReportsAnalytics() => View();

    [HttpGet]
    public IActionResult SpecialistApprovals() => View();

    [HttpGet]
    public IActionResult SpecialistsManagement() => View();

    [HttpGet]
    public IActionResult SupportRequests() => View();

    [HttpGet]
    public IActionResult UsersManagement() => View();

}
