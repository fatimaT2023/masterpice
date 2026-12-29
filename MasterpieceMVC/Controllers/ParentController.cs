using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// The pages open at /Controller/Action (the default route in Program.cs).
[Authorize(Roles = AppRoles.Parent)]
public class ParentController(Microsoft.AspNetCore.Identity.UserManager<Models.Entities.ApplicationUser> users) : Controller
{
    [HttpGet]
    public IActionResult AboutMe() => View();

    [HttpGet]
    public IActionResult Activities() => View();

    [HttpGet]
    public IActionResult AiAssistant() => View();

    [HttpGet]
    public IActionResult Album() => View();

    [HttpGet]
    public IActionResult Booking() => View();

    [HttpGet]
    public IActionResult Bookings() => View();

    [HttpGet]
    public IActionResult Challenges() => View();

    [HttpGet]
    public IActionResult ChildHistory() => View();

    [HttpGet]
    public IActionResult ChildProfile() => View();

    [HttpGet]
    public IActionResult DailyActivity() => View();

    [HttpGet]
    public IActionResult FollowUpRequest() => View();

    [HttpGet]
    public IActionResult GettingStarted() => View();

    [HttpGet]
    public IActionResult Guide() => View();

    [HttpGet]
    public IActionResult Health() => View();

    [HttpGet]
    public IActionResult HelpCenter() => View();

    [HttpGet]
    public IActionResult InvitedChild() => View();

    [HttpGet]
    public IActionResult Messages() => View();

    [HttpGet]
    public IActionResult Milestones() => View();

    [HttpGet]
    public IActionResult Onboarding() => View();

    [HttpGet]
    public IActionResult ParentDashboard() => View();

    [HttpGet]
    public IActionResult Payment() => View();

    [HttpGet]
    public IActionResult PlayOnScreen() => View();

    [HttpGet]
    public IActionResult Screening() => View();

    [HttpGet]
    public IActionResult Settings() => View();

    [HttpGet]
    public async Task<IActionResult> SpecialistProfile(string? specialist, [FromServices] Services.SpecialistPostService posts) =>
        await users.GetUserAsync(User) is { } me ? View(await posts.ProfileAsync(specialist, me)) : Challenge();

    // The posts this parent saved, from every specialist.
    [HttpGet]
    public async Task<IActionResult> SavedPosts([FromServices] Services.PostTalkService talk) =>
        await users.GetUserAsync(User) is { } me ? View(await talk.SavedAsync(me)) : Challenge();

    // The review after a session, written on the specialist's page (the appointments page has it too).
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(string? specialist, string? booking, int stars, string? text, bool named, [FromServices] Services.BookingService bookings)
    {
        if (await users.GetUserAsync(User) is not { } me) return Challenge();
        var result = await bookings.ReviewAsync(me, booking, stars, text, named);
        var note = result ?? new Services.Words("Thank you. Families see your review now.", "شكرًا، صار تقييمكم ظاهر للأهل.");
        (TempData["NoteEnglish"], TempData["NoteArabic"], TempData["NoteProblem"]) = (note.English, note.Arabic, result != null);
        return RedirectToAction(nameof(SpecialistProfile), new { specialist, part = "reviews" });
    }

    [HttpGet]
    public IActionResult SpecialistReport() => View();

    [HttpGet]
    public IActionResult Specialists() => View();

    [HttpGet]
    public IActionResult StartGuide() => View();

    [HttpGet]
    public IActionResult Subscription() => View();

    [HttpGet]
    public IActionResult SupportAreas() => View();

    [HttpGet]
    public IActionResult SupportDetail() => LocalRedirect("/Parent/SupportAreas" + Request.QueryString); // old links: the topic opens in a window there

    [HttpGet]
    public IActionResult SupportDiscovery() => View();

    [HttpGet]
    public IActionResult SupportJourney() => View();

    [HttpGet]
    public IActionResult SupportPractice() => View();

    [HttpGet]
    public IActionResult SupportTools() => View();

    [HttpGet]
    public IActionResult SupportVisit() => View();

}
