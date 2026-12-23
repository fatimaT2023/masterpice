using MasterpieceMVC.Data;
using MasterpieceMVC.Models.ViewModels;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

// Existing .html URLs are MVC routes, not static HTML files.
public class HomeController(ILogger<HomeController> logger) : Controller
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
    public async Task<IActionResult> Index([FromServices] ApplicationDbContext db, [FromServices] SpecialistDirectory directory)
    {
        var pricing = new HomePricingViewModel();
        try
        {
            pricing.Plans = await db.Plans.AsNoTracking().OrderBy(p => p.MonthlyPrice)
                .Select(p => new HomePricingViewModel.PlanCard { Name = p.Name, MonthlyPrice = p.MonthlyPrice, MaxChildren = p.MaxChildren, DailyActivities = p.DailyActivities })
                .ToListAsync();
            pricing.CommissionRate = await directory.CommissionRateAsync();
        }
        catch (Exception ex)
        {
            // The home page must still open if the database is unreachable; the cards then show their defaults.
            logger.LogWarning(ex, "Could not read plans for the home page.");
        }
        return View(pricing);
    }

}
