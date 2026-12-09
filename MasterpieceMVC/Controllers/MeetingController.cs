using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// Existing .html URLs are MVC routes, not static HTML files.
[Authorize]
public class MeetingController : Controller
{
    [HttpGet("/meetingZoom/index.html")]
    public IActionResult Index() => View();

}
