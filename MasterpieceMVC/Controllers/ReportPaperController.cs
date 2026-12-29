using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>A specialist's report as an A4 page to print or save as a PDF: the same page for the specialist and the family.</summary>
[Authorize(Roles = AppRoles.Parent + "," + AppRoles.Specialist)]
public class ReportPaperController(SpecialistFamilyService family, UserManager<ApplicationUser> users) : Controller
{
    /// <param name="lang">ar or en. When it is not given, the headings follow the language the report is written in.</param>
    [HttpGet]
    public async Task<IActionResult> Index(string? booking, string? lang)
    {
        if (await family.PaperAsync(users.GetUserId(User)!, booking) is not { } paper) return NotFound();
        ViewData["Arabic"] = lang is "ar" or "en" ? lang == "ar" : AiAssistantService.IsArabic(paper.Page.Report.Summary ?? "");
        return View(paper);
    }
}
