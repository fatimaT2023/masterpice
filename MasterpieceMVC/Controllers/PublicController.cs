using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// Existing .html URLs are MVC routes, not static HTML files.
public class PublicController : Controller
{
    [HttpGet("/public/about.html")]
    public IActionResult About() => View();

    [HttpGet("/public/caregiver-invitation.html")]
    public IActionResult CaregiverInvitation() => View();

    [HttpGet("/public/demo-accounts.html")]
    public IActionResult DemoAccounts() => View();

    [HttpGet("/public/demo-showcase.html")]
    public IActionResult DemoShowcase() => View();

    [HttpGet("/public/forgot-password.html")]
    public IActionResult ForgotPassword() => View();

    [HttpGet("/public/help-center.html")]
    public IActionResult HelpCenter() => View();

    [HttpGet("/public/index.html")]
    public IActionResult Index() => View();

}
