using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// The pages open at /Controller/Action (the default route in Program.cs).
[Authorize]
public class MeetingController : Controller
{
    [HttpGet]
    public IActionResult Index() => View();

}
