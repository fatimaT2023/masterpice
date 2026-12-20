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
// the AI knowledge base and safety rules, the content lists and each child's primary caregiver.
// Normal MVC POST actions (shared/rafiq-data.js, anti-forgery token). Every decision is recorded in AdminActions.
[Authorize(Roles = AppRoles.Admin)]
[Route("admin/data")]
public partial class AdminDataController(
    ApplicationDbContext db,
    FamilyService families,
    BookingService bookings,
    AdminContentService content,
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
        var specialist = await db.Specialists.Include(s => s.User).FirstOrDefaultAsync(s => s.ClientId == Str(input, "id"));
        if (specialist == null) return NotFound("This specialist no longer exists.");

        var status = Str(input, "status");
        var from = specialist.VerificationStatus;
        if (status == from) return Ok();   // other fields of the record are not the admin's to change
        var review = SpecialistDirectory.ParseObject(specialist.ReviewJson);
        var now = DateTime.UtcNow;
        string? reason;

        switch (status)
        {
            case "approved" when from is "pending" or "needs_changes" or "rejected":
                // Approval needs the four checks and a note of what was verified.
                var checklist = input["reviewChecklist"] as JsonObject;
                var evidence = Str(input, "reviewEvidence")?.Trim() ?? "";
                if (checklist == null || checklist.Count < 4 || checklist.Any(c => c.Value?.GetValue<bool>() != true))
                    return BadRequest("Complete all four verification items first.");
                if (evidence.Length < 10) return BadRequest("Add verification notes (at least 10 characters).");
                review["reviewChecklist"] = checklist.DeepClone();
                review["reviewEvidence"] = Trim(evidence, 1000);
                specialist.ApprovedAt = now;
                reason = evidence;
                break;
            case "approved" when from == "suspended":
                review["reactivatedAt"] = now.ToString("o");
                review.Remove("suspendedAt");
                review.Remove("suspensionReason");
                reason = "Reactivated";
                break;
            case "rejected" when from is "pending" or "needs_changes":
                reason = Str(input, "rejectionReason")?.Trim();
                if (reason is not { Length: >= 5 and <= 500 }) return BadRequest("Enter a reason between 5 and 500 characters.");
                review["rejectionReason"] = reason;
                review["rejectedAt"] = now.ToString("o");
                specialist.ApprovedAt = null;
                break;
            case "needs_changes" when from == "pending":
                reason = Str(input, "changesRequestReason")?.Trim();
                if (reason is not { Length: >= 5 and <= 500 }) return BadRequest("Enter a reason between 5 and 500 characters.");
                review["changesRequestReason"] = reason;
                review["changesRequestedAt"] = now.ToString("o");
                break;
            case "suspended" when from == "approved":
                reason = Str(input, "suspensionReason")?.Trim();
                if (reason is not { Length: >= 5 and <= 500 }) return BadRequest("Enter a reason between 5 and 500 characters.");
                review["suspensionReason"] = reason;
                review["suspendedAt"] = now.ToString("o");
                break;
            default:
                return BadRequest("This status change is not allowed.");
        }

        var history = review["reviewHistory"] as JsonArray ?? new JsonArray();
        history.Add(new JsonObject { ["status"] = status, ["reason"] = reason, ["at"] = now.ToString("o"), ["by"] = admin.Email });
        review["reviewHistory"] = history.DeepClone();
        review["reviewedAt"] = now.ToString("o");
        review["reviewedBy"] = admin.Email;
        specialist.ReviewJson = review.ToJsonString();
        specialist.VerificationStatus = status!;
        specialist.UpdatedAt = now;

        db.AdminActions.Add(new AdminAction
        {
            ActionType = "specialist-" + status, Reason = Trim(reason, 500), UserId = admin.Id,
            SpecialistId = specialist.SpecialistId, TargetUserId = specialist.UserId, CreatedAt = now
        });
        await db.SaveChangesAsync();
        logger.LogInformation("Specialist {Id}: {From} -> {To} by {Admin}.", specialist.SpecialistId, from, status, admin.Id);
        return Ok();
    }

    // ---------------- Account activation ----------------

    [HttpPost("account-status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AccountStatus([FromForm] string json)
    {
        var admin = await userManager.GetUserAsync(User);
        if (admin == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The request could not be read.");

        var accountId = Str(input, "accountId");
        var user = await userManager.FindByIdAsync(accountId ?? "")
                   ?? (await db.Specialists.Include(s => s.User).FirstOrDefaultAsync(s => s.ClientId == accountId))?.User;
        if (user == null) return NotFound("The account no longer exists.");
        if (user.Id == admin.Id || await userManager.IsInRoleAsync(user, AppRoles.Admin))
            return BadRequest("Administrator accounts cannot be changed here.");

        var status = Str(input, "status");
        if (status is not ("active" or "inactive")) return BadRequest("Unknown status.");
        var reason = Str(input, "reason")?.Trim();
        if (reason is not { Length: >= 5 and <= 500 }) return BadRequest("Enter a reason between 5 and 500 characters.");
        if (user.Status == status) return Ok();

        user.Status = status;
        await userManager.UpdateAsync(user);
        // A new security stamp ends the person's open sessions (checked every minute, see Program.cs).
        await userManager.UpdateSecurityStampAsync(user);

        var impact = new JsonObject();
        if (status == "inactive")
        {
            // Families whose billing this person manages: pause billing, stop renewal, cancel pending hand-overs.
            var managed = await db.Families.Where(f => f.BillingUserId == user.Id || (f.BillingUserId == null && f.UserId == user.Id)).ToListAsync();
            var paused = new JsonArray();
            foreach (var family in managed)
            {
                family.BillingPaused = true;
                family.BillingNote = "Billing is paused because its manager is inactive. Paid benefits remain available.";
                var active = await families.ActiveSubscriptionAsync(family.FamilyId);
                if (active != null) active.CancelAtPeriodEnd = true;
                foreach (var t in db.BillingTransfers.Where(t => t.FamilyId == family.FamilyId && t.Status == "pending")) t.Status = "cancelled";
                paused.Add(FamilyService.FamilyClientId(family));
            }
            impact["families"] = paused;

            // Children this person was responsible for wait for an administrator to assign someone else
            // (the page may already have handed some of them to another caregiver just before this).
            var held = new JsonArray();
            foreach (var child in await db.Children.Include(c => c.Family)
                         .Where(c => c.ArchivedAt == null && (c.PrimaryManagerId == user.Id || (c.PrimaryManagerId == null && c.Family.UserId == user.Id))).ToListAsync())
            {
                child.ResponsibilityHold = true;
                held.Add(child.ClientId);
            }
            impact["children"] = held;
        }

        db.AdminActions.Add(new AdminAction
        {
            ActionType = status == "inactive" ? "account-deactivated" : "account-reactivated",
            Reason = reason, UserId = admin.Id, TargetUserId = user.Id,
            DetailsJson = new JsonObject { ["role"] = Str(input, "role"), ["email"] = user.Email, ["impact"] = impact }.ToJsonString()
        });
        await db.SaveChangesAsync();
        logger.LogInformation("Account {User} set to {Status} by {Admin}.", user.Id, status, admin.Id);
        return Ok();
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
        switch (key)
        {
            case "commissionRate":
                if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) || rate < 0 || rate > 100)
                    return BadRequest("The commission must be between 0 and 100%.");
                value = rate.ToString(CultureInfo.InvariantCulture);
                break;
            case "adminSettings":
                if (value != null && (value.Length > 20000 || Parse(value) is not JsonObject)) return BadRequest("The settings could not be read.");
                break;
            default:
                return BadRequest("Unknown setting.");
        }

        var setting = await db.AppSettings.FindAsync(key);
        if (setting == null) db.AppSettings.Add(setting = new AppSetting { SettingKey = key });
        var old = setting.Value;
        setting.Value = value;
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedByUserId = admin.Id;
        if (key == "commissionRate")
            db.AdminActions.Add(new AdminAction { ActionType = "commission-changed", Reason = $"{old ?? "10"}% -> {value}%", UserId = admin.Id });
        await db.SaveChangesAsync();
        return Ok();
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

    // ---------------- AI governance and content ----------------

    [HttpPost("ai-knowledge")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AiKnowledge([FromForm] string? json) => await WithAdmin(a => content.SaveKnowledgeAsync(a, json));

    [HttpPost("ai-safety")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AiSafety([FromForm] string? json) => await WithAdmin(a => content.SaveSafetyAsync(a, json));

    [HttpPost("content")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveContent([FromForm] string? key, [FromForm] string? json) => await WithAdmin(a => content.SaveContentAsync(a, key, json));

    private async Task<IActionResult> WithAdmin(Func<ApplicationUser, Task<AdminContentService.Result>> save)
    {
        var admin = await userManager.GetUserAsync(User);
        if (admin == null) return Unauthorized();
        var r = await save(admin);
        return r.Status == 200 ? Ok() : StatusCode(r.Status, r.Message);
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
