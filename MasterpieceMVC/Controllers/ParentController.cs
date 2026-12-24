using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// Existing .html URLs are MVC routes, not static HTML files.
[Authorize(Roles = AppRoles.Parent)]
public class ParentController : Controller
{
    [HttpGet("/parent/about-me.html")]
    public IActionResult AboutMe() => View();

    [HttpGet("/parent/activities.html")]
    public IActionResult Activities() => View();

    [HttpGet("/parent/ai-assistant.html")]
    public IActionResult AiAssistant() => View();

    [HttpGet("/parent/album.html")]
    public IActionResult Album() => View();

    [HttpGet("/parent/booking.html")]
    public IActionResult Booking() => View();

    [HttpGet("/parent/bookings.html")]
    public IActionResult Bookings() => View();

    [HttpGet("/parent/challenges.html")]
    public IActionResult Challenges() => View();

    [HttpGet("/parent/child-history.html")]
    public IActionResult ChildHistory() => View();

    [HttpGet("/parent/child-profile.html")]
    public IActionResult ChildProfile() => View();

    [HttpGet("/parent/daily-activity.html")]
    public IActionResult DailyActivity() => View();

    [HttpGet("/parent/follow-up-request.html")]
    public IActionResult FollowUpRequest() => View();

    [HttpGet("/parent/getting-started.html")]
    public IActionResult GettingStarted() => View();

    [HttpGet("/parent/guide.html")]
    public IActionResult Guide() => View();

    [HttpGet("/parent/health.html")]
    public IActionResult Health() => View();

    [HttpGet("/parent/invited-child.html")]
    public IActionResult InvitedChild() => View();

    [HttpGet("/parent/messages.html")]
    public IActionResult Messages() => View();

    [HttpGet("/parent/milestones.html")]
    public IActionResult Milestones() => View();

    [HttpGet("/parent/onboarding.html")]
    public IActionResult Onboarding() => View();

    [HttpGet("/parent/parent-dashboard.html")]
    public IActionResult ParentDashboard() => View();

    [HttpGet("/parent/payment.html")]
    public IActionResult Payment() => View();

    [HttpGet("/parent/play-on-screen.html")]
    public IActionResult PlayOnScreen() => View();

    [HttpGet("/parent/screening.html")]
    public IActionResult Screening() => View();

    [HttpGet("/parent/settings.html")]
    public IActionResult Settings() => View();

    [HttpGet("/parent/specialist-profile.html")]
    public IActionResult SpecialistProfile() => View();

    [HttpGet("/parent/specialist-report.html")]
    public IActionResult SpecialistReport() => View();

    [HttpGet("/parent/specialists.html")]
    public IActionResult Specialists() => View();

    [HttpGet("/parent/start-guide.html")]
    public IActionResult StartGuide() => View();

    [HttpGet("/parent/subscription.html")]
    public IActionResult Subscription() => View();

    [HttpGet("/parent/support-areas.html")]
    public IActionResult SupportAreas() => View();

    [HttpGet("/parent/support-detail.html")]
    public IActionResult SupportDetail() => LocalRedirect("/parent/support-areas.html" + Request.QueryString); // old links: the topic opens in a window there

    [HttpGet("/parent/support-discovery.html")]
    public IActionResult SupportDiscovery() => View();

    [HttpGet("/parent/support-journey.html")]
    public IActionResult SupportJourney() => View();

    [HttpGet("/parent/support-practice.html")]
    public IActionResult SupportPractice() => View();

    [HttpGet("/parent/support-tools.html")]
    public IActionResult SupportTools() => View();

    [HttpGet("/parent/support-visit.html")]
    public IActionResult SupportVisit() => View();

}
