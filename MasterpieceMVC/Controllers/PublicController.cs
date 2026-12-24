using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// The pages open at /Controller/Action (the default route in Program.cs).
public class PublicController : Controller
{
    [HttpGet]
    public IActionResult About() => View();

    [HttpGet]
    public IActionResult CaregiverInvitation() => View();

    [HttpGet]
    public IActionResult HelpCenter() => View();

    [HttpGet]
    public IActionResult Index() => View();

}
