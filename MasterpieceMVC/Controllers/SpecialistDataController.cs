using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

// Saves made by the specialist pages (sign-up form, profile, settings). Normal MVC POST actions sent by
// shared/rafiq-data.js with the anti-forgery token. Approval status is never taken from the browser.
[Authorize(Roles = AppRoles.Specialist)]
[Route("specialist/data")]
public partial class SpecialistDataController(
    ApplicationDbContext db,
    SpecialistDirectory directory,
    BookingService bookings,
    ReportService reports,
    MessagingService messaging,
    UserManager<ApplicationUser> userManager,
    ILogger<SpecialistDataController> logger) : Controller
{
    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex ClientIdPattern();

    

    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        JsonObject input;
        try { input = JsonNode.Parse(json) as JsonObject ?? throw new FormatException(); _ = input.Count; }
        catch (Exception) { return BadRequest("The profile could not be read."); }

        var specialist = await db.Specialists.Include(s => s.SpecialistLanguages).Include(s => s.Specialty)
            .FirstOrDefaultAsync(s => s.UserId == me.Id);
        var isNew = specialist == null;

        // ---- validation ----
        var specialty = await db.Specialties.FirstOrDefaultAsync(s => s.SpecialtyKey == Str(input, "specialtyKey"));
        if (specialty == null) return BadRequest("Please choose your specialty.");
        var experience = Num(input, "experience");
        if (experience is null or < 0 or > 70) return BadRequest("Years of experience must be between 0 and 70.");
        var price = Num(input, "price");
        if (price is null or < 0 or > 1000) return BadRequest("Session fee must be between 0 and 1000 JOD.");
        var license = Str(input, "licenseNumber")?.Trim();
        var qualification = Str(input, "qualification")?.Trim();
        if (string.IsNullOrEmpty(license) || license.Length > 100) return BadRequest("Please enter your license number.");
        if (string.IsNullOrEmpty(qualification) || qualification.Length > 200) return BadRequest("Please enter your qualification.");
        var bio = Str(input, "bio")?.Trim();
        if (bio is { Length: > 4000 }) return BadRequest("The bio is too long (4000 characters at most).");
        var types = (input["consultationTypes"] as JsonArray)?.Select(n => n?.GetValue<string>()).ToList() ?? [];
        if (!types.Contains("online") && !types.Contains("in-person")) return BadRequest("Choose at least one consultation type.");
        var languages = (input["languages"] as JsonArray)?.Select(n => SpecialistDirectory.LanguageCode(n?.GetValue<string>())).OfType<string>().Distinct().ToList() ?? [];
        if (languages.Count == 0) return BadRequest("Choose at least one language.");

        if (isNew)
        {
            var clientId = Str(input, "id");
            if (clientId == null || !ClientIdPattern().IsMatch(clientId) || await db.Specialists.AnyAsync(s => s.ClientId == clientId))
                clientId = "specialist_" + Guid.NewGuid().ToString("N");
            specialist = new Specialist { ClientId = clientId, UserId = me.Id, VerificationStatus = "pending", Currency = "JOD", CreatedAt = DateTime.UtcNow };
            db.Specialists.Add(specialist);
        }
        else
        {
            // Changing the license or specialty of an approved profile sends it back for review.
            var credentialsChanged = specialist!.LicenseNumber != license || specialist.SpecialtyId != specialty.SpecialtyId;
            if (specialist.VerificationStatus == "approved" && credentialsChanged)
            {
                specialist.VerificationStatus = "pending";
                specialist.ApprovedAt = null;
            }
            // Re-submitting after "changes requested".
            if (specialist.VerificationStatus == "needs_changes" && Str(input, "status") == "pending")
                specialist.VerificationStatus = "pending";
        }

        specialist.Specialty = specialty;
        specialist.ExperienceYears = (int)experience;
        specialist.SessionFee = price.Value;
        specialist.LicenseNumber = license;
        specialist.Qualification = qualification;
        specialist.Bio = bio;
        specialist.OffersOnline = types.Contains("online");
        specialist.OffersInPerson = types.Contains("in-person");
        specialist.UpdatedAt = DateTime.UtcNow;

        // Name and phone belong to the account.
        var name = Str(input, "fullName")?.Trim();
        if (!string.IsNullOrEmpty(name) && name.Length <= 100) me.FullName = name;
        var phone = Str(input, "phone")?.Trim();
        if (phone is { Length: <= 30 }) me.PhoneNumber = phone;

        if (isNew) await db.SaveChangesAsync();   // the id is needed for the file folder

        // Credential documents: new uploads arrive as data: URLs; unchanged ones as their /files link.
        var stored = SpecialistDirectory.ParseObject(specialist.ProfileJson)["_proofs"] as JsonObject ?? new JsonObject();
        stored = (JsonObject)stored.DeepClone();
        if (input["credentialProofs"] is JsonObject proofs && specialist.VerificationStatus is "pending" or "needs_changes")
        {
            foreach (var key in SpecialistDirectory.ProofKeys)
            {
                if (proofs[key] is not JsonObject doc) continue;
                if (doc["data"]?.GetValue<string>()?.StartsWith("data:") != true) continue;
                var (meta, error) = await directory.SaveProofAsync(specialist, key, doc);
                if (error != null) return BadRequest(error);
                stored[key] = meta;
            }
        }
        if (isNew && SpecialistDirectory.ProofKeys.Any(k => stored[k] == null))
        {
            db.Specialists.Remove(specialist);
            await db.SaveChangesAsync();
            return BadRequest("Attach your license and qualification documents.");
        }
        specialist.CredentialFileName = stored["licenseProof"]?["name"]?.GetValue<string>();

        foreach (var key in SpecialistDirectory.ServerOwnedFields) input.Remove(key);
        foreach (var key in new[] { "fullName", "phone" }) input.Remove(key);
        input["_proofs"] = stored;
        input[SpecialistDirectory.NoticesField] = SpecialistDirectory.ParseObject(specialist.ProfileJson)[SpecialistDirectory.NoticesField]?.DeepClone();
        specialist.ProfileJson = input.ToJsonString();

        db.SpecialistLanguages.RemoveRange(specialist.SpecialistLanguages.Where(l => !languages.Contains(l.Language)));
        foreach (var language in languages.Where(l => specialist.SpecialistLanguages.All(x => x.Language != l)))
            db.SpecialistLanguages.Add(new SpecialistLanguage { SpecialistId = specialist.SpecialistId, Language = language });

        await userManager.UpdateAsync(me);
        await db.SaveChangesAsync();
        logger.LogInformation("Specialist profile {Id} saved ({Status}).", specialist.SpecialistId, specialist.VerificationStatus);
        return Ok();
    }

    // ---------------- Appointments, session notes, working hours ----------------

    [HttpPost("booking")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> SaveBooking([FromForm] string json) => WithApproved(json, bookings.SpecialistSaveAsync);

    [HttpPost("consultation")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> SaveConsultation([FromForm] string json) => WithApproved(json, bookings.SaveNotesAsync);

    [HttpPost("report")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> SubmitReport([FromForm] string json) =>
        WithApproved(json, async (s, input) => { var r = await reports.SubmitAsync(s, input); return new BookingService.Result(r.Status, r.Message); });

    [HttpPost("availability")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> SaveAvailability([FromForm] string json) => WithApproved(json, bookings.SaveAvailabilityAsync);

    // ---------------- Messages and follow-up requests from families ----------------

    [HttpPost("message")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> SendMessage([FromForm] string threadId, [FromForm] string json) =>
        WithApprovedUser(json, (me, s, input) => messaging.SendAsync(me, s, threadId, input));

    // The specialist's conversations as they are now (the open messages page asks every few seconds).
    [HttpGet("messages")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Messages(string? version)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        var specialist = await db.Specialists.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == me.Id);
        if (specialist is not { VerificationStatus: "approved" } || me.Status != "active") return StatusCode(StatusCodes.Status403Forbidden, "Not allowed.");
        var (values, now) = await messaging.CurrentAsync(messaging.ForSpecialist(specialist.SpecialistId));
        return version == now ? NoContent() : Json(new { version = now, values });
    }

    [HttpPost("thread-read")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> ReadThread([FromForm] string threadId) =>
        WithApprovedUser("{}", (me, s, _) => messaging.MarkReadAsync(me, s, threadId));

    [HttpPost("care")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> ChangeCare([FromForm] string json) =>
        WithApprovedUser(json, (me, s, input) => messaging.ChangeConnectionAsync(me, s, input));

    [HttpPost("care-review")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> ReviewSharedEntry([FromForm] string json) =>
        WithApprovedUser(json, (me, s, input) => messaging.ReviewAsync(me, s, input));

    private async Task<IActionResult> WithApprovedUser(string json, Func<ApplicationUser, Specialist, JsonObject, Task<MessagingService.Result>> save)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        JsonObject input;
        try { input = JsonNode.Parse(json) as JsonObject ?? throw new FormatException(); }
        catch (Exception) { return BadRequest("The data could not be read."); }
        var specialist = await db.Specialists.Include(s => s.User).FirstOrDefaultAsync(s => s.UserId == me.Id);
        if (specialist is not { VerificationStatus: "approved" } || me.Status != "active") return StatusCode(StatusCodes.Status403Forbidden, "Not allowed.");
        var result = await save(me, specialist, input);
        return result.Status == 200 ? Ok() : StatusCode(result.Status, result.Message);
    }

    // Only an approved specialist with an active account works with appointments.
    private async Task<IActionResult> WithApproved(string json, Func<Specialist, JsonObject, Task<BookingService.Result>> save)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        JsonObject input;
        try { input = JsonNode.Parse(json) as JsonObject ?? throw new FormatException(); _ = input.Count; }
        catch (Exception) { return BadRequest("The data could not be read."); }
        var specialist = await db.Specialists.FirstOrDefaultAsync(s => s.UserId == me.Id);
        if (specialist is not { VerificationStatus: "approved" } || me.Status != "active") return StatusCode(StatusCodes.Status403Forbidden, "Not allowed.");
        var result = await save(specialist, input);
        return result.Status == 200 ? Ok() : StatusCode(result.Status, result.Message);
    }

    private static string? Str(JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static decimal? Num(JsonObject o, string key)
    {
        if (o[key] is not JsonValue v) return null;
        if (v.TryGetValue<decimal>(out var d)) return d;
        return v.TryGetValue<string>(out var s) && decimal.TryParse(s, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out d) ? d : null;
    }
}
