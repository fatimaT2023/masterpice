using MasterpieceMVC.Data;
using MasterpieceMVC.Models.ViewModels;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

// The pages open at /Controller/Action (the default route in Program.cs).
public class HomeController(ILogger<HomeController> logger) : Controller
{
    [HttpGet("/Home/Error")]
    public IActionResult Error() => Problem("An unexpected error occurred.");

    [HttpGet]
    public IActionResult About() => View();

    [HttpGet]
    public IActionResult Contact() => View();

    [HttpGet]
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
