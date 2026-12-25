using System.Globalization;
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

// Saves made by the admin pages: specialist approvals, account activation, platform settings, the audit log,
// billing requests and each child's primary caregiver. The staff assistant and the tests use them; the pages use AdminController.
// Normal MVC POST actions (shared/rafiq-data.js, anti-forgery token). Every decision is recorded in AdminActions.
[Authorize(Roles = AppRoles.Admin)]
[Route("admin/data")]
public partial class AdminDataController(
    ApplicationDbContext db,
    FamilyService families,
    BookingService bookings,
    AdminPeopleService people, AdminPlatformService platform,
    UserManager<ApplicationUser> userManager,
    ILogger<AdminDataController> logger) : Controller
{
    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex ClientIdPattern();

    // ---------------- Specialist approval / suspension ----------------

    [HttpPost("specialist-status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SpecialistStatus([FromForm] string json)
    {
        var admin = await userManager.GetUserAsync(User);
        if (admin == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The decision could not be read.");
        var status = Str(input, "status");
        var reason = Str(input, status switch { "rejected" => "rejectionReason", "needs_changes" => "changesRequestReason", _ => "suspensionReason" });
        return Reply(await people.DecideAsync(admin, Str(input, "id"), status, reason, input["reviewChecklist"] as JsonObject, Str(input, "reviewEvidence")));
    }

    // The rules live in AdminPeopleService; the admin pages drawn in Razor use the same ones.
    private IActionResult Reply(AdminPeopleService.Result r) => r.Ok ? Ok() : StatusCode(r.Status, r.English);

    // ---------------- Account activation ----------------

    [HttpPost("account-status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AccountStatus([FromForm] string json)
    {
        var admin = await userManager.GetUserAsync(User);
        if (admin == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The request could not be read.");

        return Reply(await people.SetAccountAsync(admin, Str(input, "accountId"), Str(input, "status"), Str(input, "reason")));
    }

    // Other administrative notes the pages record (billing requests, family actions ...).
    // Account and specialist decisions are logged by the actions above, so they are skipped here.
    [HttpPost("audit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Audit([FromForm] string json)
    {
        var admin = await userManager.GetUserAsync(User);
        if (admin == null) return Unauthorized();
        if (Parse(json) is not JsonObject entry) return BadRequest("The entry could not be read.");
        var action = Str(entry, "action");
        if (string.IsNullOrEmpty(action) || action.Length > 50) return BadRequest("Unknown action.");
        if (action is "account-deactivated" or "account-reactivated") return Ok();

        var target = Str(entry, "accountId") ?? Str(entry, "to");
        if (target != null && !await db.Users.AnyAsync(u => u.Id == target)) target = null;
        foreach (var key in new[] { "id", "updatedBy", "updatedAt" }) entry.Remove(key);
        db.AdminActions.Add(new AdminAction
        {
            ActionType = action, Reason = Trim(Str(entry, "reason"), 500), UserId = admin.Id, TargetUserId = target,
            DetailsJson = Trim(entry.ToJsonString(), 4000)
        });
        await db.SaveChangesAsync();
        return Ok();
    }

    // ---------------- Platform settings ----------------

    [HttpPost("setting")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Setting([FromForm] string key, [FromForm] string? value)
    {
        var admin = await userManager.GetUserAsync(User);
        if (admin == null) return Unauthorized();
        return key == "commissionRate" ? Reply(await platform.SetCommissionAsync(admin, value)) : BadRequest("Unknown setting.");
    }

    // ---------------- Family billing (family directory page) ----------------

    [HttpPost("family")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Family([FromForm] string json)
    {
        if (Parse(json) is not JsonObject input) return BadRequest("The family could not be read.");
        var family = await families.FindFamilyByClientIdAsync(Str(input, "id"));
        if (family == null) return NotFound("This family no longer exists.");
        if (input["billingPaused"] is JsonValue paused && paused.TryGetValue<bool>(out var p)) family.BillingPaused = p;
        if (input.ContainsKey("billingResetReason")) family.BillingNote = Trim(Str(input, "billingResetReason"), 300);
        await db.SaveChangesAsync();
        return Ok();
    }

    // An administrator asks a family member to take over billing; that member accepts on their subscription page.
    [HttpPost("billing-transfer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BillingTransfer([FromForm] string json)
    {
        if (Parse(json) is not JsonObject input) return BadRequest("The request could not be read.");
        var clientId = Str(input, "id");
        if (clientId == null || !ClientIdPattern().IsMatch(clientId)) return BadRequest("Invalid request id.");
        var existing = await db.BillingTransfers.FirstOrDefaultAsync(t => t.ClientId == clientId);
        if (existing != null)
        {
            if (existing.Status == "pending" && Str(input, "status") == "cancelled") { existing.Status = "cancelled"; await db.SaveChangesAsync(); }
            return Ok();
        }
        if (Str(input, "status") != "pending") return Ok();
        var family = await families.FindFamilyByClientIdAsync(Str(input, "familyId"));
        var to = Str(input, "to");
        if (family == null || to == null || !await families.IsMemberAsync(family.FamilyId, to)) return BadRequest("Choose an active member of this family.");
        var target = await userManager.FindByIdAsync(to);
        if (target == null || target.Status == "inactive") return BadRequest("Choose an active member of this family.");

        foreach (var old in db.BillingTransfers.Where(t => t.FamilyId == family.FamilyId && t.Status == "pending")) old.Status = "cancelled";
        db.BillingTransfers.Add(new BillingTransfer
        {
            ClientId = clientId, FamilyId = family.FamilyId, FromUserId = FamilyService.BillingUserId(family), ToUserId = to,
            Status = "pending", AdminRequested = true
        });
        await db.SaveChangesAsync();
        return Ok();
    }

    // ---------------- Primary caregiver of a child (family directory page) ----------------

    // The page sends the child with primaryManagerId / responsibilityHold changed. The new caregiver must be an
    // active account already linked to the child (the family owner or someone who accepted an invitation for it).
    [HttpPost("child-primary")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChildPrimary([FromForm] string json)
    {
        if (Parse(json) is not JsonObject input) return BadRequest("The child could not be read.");
        var child = await db.Children.Include(c => c.Family).FirstOrDefaultAsync(c => c.ClientId == Str(input, "id"));
        if (child == null) return NotFound("This child profile no longer exists.");
        var to = Str(input, "primaryManagerId");
        var hold = input["responsibilityHold"] is JsonValue h && h.TryGetValue<bool>(out var hv) && hv;
        if (to != null && to != FamilyService.PrimaryManagerId(child))
        {
            var person = await userManager.FindByIdAsync(to);
            var linked = person != null && (child.Family.UserId == to ||
                await db.FamilyInvitations.AnyAsync(i => i.ChildId == child.ChildId && i.Status == "accepted" && i.AcceptedUserId == to));
            if (!linked || person!.Status == "inactive" || await userManager.IsInRoleAsync(person, AppRoles.Admin))
                return BadRequest("Choose an active caregiver already linked to this child.");
            child.PrimaryManagerId = to == child.Family.UserId ? null : to;
        }
        child.ResponsibilityHold = hold;
        child.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok();
    }

    // ---------------- helpers ----------------

    // ---------------- Session payments: transfer to the specialist / refund ----------------

    [HttpPost("booking")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBooking([FromForm] string json)
    {
        var admin = await userManager.GetUserAsync(User);
        if (admin == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The appointment could not be read.");
        var result = await bookings.AdminSaveAsync(admin, input);
        return result.Status == 200 ? Ok() : StatusCode(result.Status, result.Message);
    }

    private static JsonNode? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        // Reading Count makes duplicate property names fail here (400) instead of later (500).
        try { var node = JsonNode.Parse(json); if (node is JsonObject o) _ = o.Count; return node; }
        catch (Exception e) when (e is System.Text.Json.JsonException or ArgumentException) { return null; }
    }

    private static string? Str(JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static string? Trim(string? value, int max) =>
        string.IsNullOrEmpty(value) ? value : value.Length <= max ? value : value[..max];
}
