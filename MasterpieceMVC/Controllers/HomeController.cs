using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// Existing .html URLs are MVC routes, not static HTML files.
public class HomeController : Controller
{
    [HttpGet("/")]
    public IActionResult Start() => LocalRedirect("/home/index.html");

    [HttpGet("/Home/Error")]
    public IActionResult Error() => Problem("An unexpected error occurred.");

    [HttpGet("/home/about.html")]
    public IActionResult About() => View();

    [HttpGet("/home/contact.html")]
    public IActionResult Contact() => View();

    [HttpGet("/home/index.html")]
    public IActionResult Index() => View();

}
