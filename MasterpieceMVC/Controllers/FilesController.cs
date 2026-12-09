using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

// Private files. They live in App_Data (not wwwroot), so the only way to open one is through these checks.
[Authorize]
public class FilesController(ApplicationDbContext db, SpecialistDirectory directory, FamilyService families, ChildRecordService records,
    UserManager<Models.Entities.ApplicationUser> userManager) : Controller
{
    // A specialist's license / qualification document: the specialist and administrators only.
    [HttpGet("/files/credential/{clientId}/{key}")]
    public async Task<IActionResult> Credential(string clientId, string key)
    {
        var specialist = await db.Specialists.AsNoTracking().FirstOrDefaultAsync(s => s.ClientId == clientId);
        if (specialist == null) return NotFound();
        if (!User.IsInRole(AppRoles.Admin) && specialist.UserId != userManager.GetUserId(User)) return Forbid();

        var path = directory.ProofPath(specialist, key);
        if (path == null) return NotFound();
        var type = Path.GetExtension(path) switch { ".pdf" => "application/pdf", ".png" => "image/png", _ => "image/jpeg" };
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(path, type);
    }

    // A photo of the child album: only caregivers who may open the child.
    [HttpGet("/files/album/{clientId}")]
    public async Task<IActionResult> AlbumPhoto(string clientId)
    {
        var photo = await db.AlbumPhotos.AsNoTracking().FirstOrDefaultAsync(p => p.ClientId == clientId);
        if (photo == null) return NotFound();
        var me = userManager.GetUserId(User);
        if (me == null || !User.IsInRole(AppRoles.Parent) || !await families.CanAccessChildAsync(photo.ChildId, me)) return Forbid();
        var path = records.PhotoPath(photo);
        if (path == null) return NotFound();
        Response.Headers.CacheControl = "private, max-age=3600";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(path, photo.ContentType);
    }
}
