using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.ViewComponents;

public record StaffNavModel(string Role, string Controller, string Page, StaffArea[] Areas, string Name, string? SpecialtyEnglish, string? SpecialtyArabic, string Initials, Dictionary<string, int> Counts, List<DeskNews>? News = null)
{
    /// <summary>What waits, beside its page.</summary>
    public int Count(params StaffPage[] pages) => pages.Sum(p => Counts.GetValueOrDefault(p.Action));
    public static string Short(int n) => n > 9 ? "9+" : n == 0 ? "" : n.ToString();

    public bool IsAdmin => Role == AppRoles.Admin;
    public string SettingsPage => StaffMenu.SettingsPage(Role);
    public StaffArea? Current => Areas.FirstOrDefault(a => a.Holds(Page));
}

/// <summary>
/// Side bar of the specialist and admin pages: @await Component.InvokeAsync("StaffNav").
/// With view: "Tabs" it draws the pages of the open area, under the page title.
/// </summary>
public class StaffNavViewComponent(UserManager<ApplicationUser> users, ApplicationDbContext db, AdminDeskService desk, SpecialistNewsService own) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string view = "Default")
    {
        var controller = RouteData.Values["controller"]?.ToString() ?? "";
        var page = RouteData.Values["action"]?.ToString() ?? "";
        var role = controller == "Admin" ? AppRoles.Admin : AppRoles.Specialist;
        var areas = StaffMenu.For(role);
        var mine = role == AppRoles.Admin ? null : await own.ReadAsync(users.GetUserId(HttpContext.User) ?? "");
        var counts = mine?.Counts ?? await desk.CountsAsync();
        if (view == "Tabs") return View("Tabs", new StaffNavModel(role, controller, page, areas, "", null, null, "", counts));

        var user = await users.GetUserAsync(HttpContext.User);
        var name = user?.FullName ?? "";
        var specialty = role == AppRoles.Specialist && user != null
            ? await db.Specialists.Where(s => s.UserId == user.Id).Select(s => s.Specialty).FirstOrDefaultAsync()
            : null;
        return View(new StaffNavModel(role, controller, page, areas, name, specialty?.NameEn, specialty?.NameAr, Initials(name), counts, mine?.News ?? await desk.NewsAsync()));
    }

    private static readonly string[] Titles = ["dr", "dr.", "mr", "mr.", "ms", "ms.", "mrs", "mrs.", "د.", "د"];
    private static string[] NameWords(string name) =>
        name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !Titles.Contains(w.ToLowerInvariant())).ToArray();

    // "Dr. Lina Saleh" -> "LS" and "Lina": titles are not part of the name.
    public static string Initials(string name)
    {
        var words = NameWords(name);
        return words.Length == 0 ? "R" : string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
    }

    public static string FirstName(string name) => NameWords(name).FirstOrDefault() ?? name;
}
