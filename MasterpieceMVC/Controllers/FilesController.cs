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
public class FilesController(ApplicationDbContext db, SpecialistDirectory directory, FamilyService families, ChildRecordService records, SpecialistPostService posts, SpecialistLookService looks,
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

    // The picture of a specialist's post: every signed-in member while the post is shown, otherwise only its writer and administrators.
    [HttpGet("/files/post/{clientId}")]
    public async Task<IActionResult> PostPicture(string clientId)
    {
        var post = await db.SpecialistPosts.AsNoTracking().Include(p => p.Specialist).ThenInclude(s => s.User).FirstOrDefaultAsync(p => p.ClientId == clientId);
        if (post == null) return NotFound();
        var shown = post.HiddenAt == null && post.Specialist.VerificationStatus == "approved" && post.Specialist.User.Status != "inactive";
        if (!shown && !User.IsInRole(AppRoles.Admin) && post.Specialist.UserId != userManager.GetUserId(User)) return NotFound();
        return Picture(posts.MediaPath(post));
    }

    // The cover picture of a specialist's profile, for every signed-in member.
    [HttpGet("/files/cover/{clientId}")]
    public async Task<IActionResult> Cover(string clientId)
    {
        var s = await db.Specialists.AsNoTracking().Include(x => x.User).FirstOrDefaultAsync(x => x.ClientId == clientId);
        if (s == null) return NotFound();
        var shown = s.VerificationStatus == "approved" && s.User.Status != "inactive";
        return shown || User.IsInRole(AppRoles.Admin) || s.UserId == userManager.GetUserId(User) ? Picture(looks.CoverPath(s)) : NotFound();
    }

    // A certificate the specialist put on the profile, for every signed-in member.
    [HttpGet("/files/certificate/{clientId}/{name}")]
    public async Task<IActionResult> Certificate(string clientId, string name)
    {
        var s = await db.Specialists.AsNoTracking().Include(x => x.User).FirstOrDefaultAsync(x => x.ClientId == clientId);
        if (s == null || !(s.ProfileJson ?? "").Contains(SpecialistPracticeService.CertificateUrl(s, name), StringComparison.Ordinal)) return NotFound();
        var shown = s.VerificationStatus == "approved" && s.User.Status != "inactive";
        return shown || User.IsInRole(AppRoles.Admin) || s.UserId == userManager.GetUserId(User) ? Picture(posts.PicturePath(s.SpecialistId, name)) : NotFound();
    }

    private IActionResult Picture(string? path)
    {
        if (path == null) return NotFound();
        Response.Headers.CacheControl = "private, max-age=300";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(path, Path.GetExtension(path) switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" });
    }
}
