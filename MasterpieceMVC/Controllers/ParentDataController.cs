using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

// Saves made by the parent pages. Each action is a normal MVC [HttpPost] that the page sends as a form
// (shared/rafiq-data.js, with the anti-forgery token). Every rule is checked here: who owns the family,
// who may open the child, the plan limit, the billing manager. Nothing the browser says is trusted.
[Authorize(Roles = AppRoles.Parent)]
[Route("parent/data")]
public partial class ParentDataController(
    ApplicationDbContext db,
    FamilyService families,
    BookingService bookings,
    ChildRecordService records,
    MessagingService messaging,
    NotificationService notices,
    AiAssistantService assistant,
    EmailService email,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ILogger<ParentDataController> logger) : Controller
{
    private static readonly string[] Relationships = ["mother", "father", "guardian", "other"];

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex ClientIdPattern();

    // ---------------- Children ----------------

    [HttpPost("child")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveChild([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The child profile could not be read.");

        var clientId = Str(input, "id");
        if (clientId == null || !ClientIdPattern().IsMatch(clientId)) return BadRequest("Invalid child id.");

        var name = Str(input, "name")?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100) return BadRequest("Please enter your child's first name (up to 100 characters).");
        if (!DateOnly.TryParse(Str(input, "dateOfBirth"), out var dob) || dob > DateOnly.FromDateTime(DateTime.UtcNow))
            return BadRequest("Please enter a valid date of birth that is not in the future.");
        DateOnly? due = DateOnly.TryParse(Str(input, "expectedDueDate"), out var d) ? d : null;
        var bornEarly = Str(input, "bornBeforeDueDate") == "yes";
        var gender = Str(input, "gender") ?? "";
        if (gender.Length > 10) gender = "";
        var relationship = Str(input, "relationship");

        var child = await db.Children.Include(c => c.Family).FirstOrDefaultAsync(c => c.ClientId == clientId);

        if (child == null)
        {
            // New child: in my family, or in a family I belong to (a shared caregiver adding a sibling).
            var family = await families.FindFamilyByClientIdAsync(Str(input, "familyId"));
            if (family == null || !await families.IsMemberAsync(family.FamilyId, me.Id))
                family = await families.GetOrCreateOwnFamilyAsync(me);

            if (await families.ActiveChildCountAsync(family.FamilyId) >= await families.MaxChildrenAsync(family.FamilyId))
                return BadRequest("Your plan limit has been reached. Upgrade to Rafiq Plus to add more children.");

            child = new Child { ClientId = clientId, FamilyId = family.FamilyId, Family = family, CreatedAt = DateTime.UtcNow };
            db.Children.Add(child);

            if (family.UserId != me.Id)
            {
                // The caregiver keeps access to the child they added.
                db.FamilyInvitations.Add(new FamilyInvitation
                {
                    Token = Guid.NewGuid().ToString("N"), Family = family, Child = child, Email = me.Email!.ToLowerInvariant(),
                    Relationship = Relationships.Contains(relationship) ? relationship! : "other",
                    Status = "accepted", InvitedByUserId = me.Id, AcceptedUserId = me.Id, RespondedAt = DateTime.UtcNow
                });
            }
        }
        else
        {
            if (!await families.CanAccessChildAsync(child.ChildId, me.Id)) return StatusCode(StatusCodes.Status403Forbidden, "Not allowed.");

            var wantsArchived = input["archivedAt"] is JsonValue;
            if (wantsArchived != child.ArchivedAt.HasValue)
            {
                if (child.Family.UserId != me.Id) return BadRequest("Only the primary caregiver can archive or restore this profile.");
                if (!wantsArchived && await families.ActiveChildCountAsync(child.FamilyId) >= await families.MaxChildrenAsync(child.FamilyId))
                    return BadRequest("Your plan limit has been reached. Upgrade to restore this profile.");
                child.ArchivedAt = wantsArchived ? DateTime.UtcNow : null;
            }
        }

        child.Name = name;
        child.DateOfBirth = dob;
        child.Gender = gender;
        child.BornEarly = bornEarly;
        child.ExpectedDueDate = bornEarly ? due : null;
        child.SupportSituation = Trim(StrDeep(input, "supportProfile", "situation"), 500);
        child.UpdatedAt = DateTime.UtcNow;

        // Everything else from the page is kept as the profile document. Ownership fields are never stored from the browser.
        var extra = ParentPageData.Extra(child)?.DeepClone();
        foreach (var key in new[] { "familyId", "parentId", "primaryManagerId", "responsibilityHold", "archivedAt", "_extra" })
            input.Remove(key);
        if (child.Family.UserId != me.Id) input.Remove("relationship");   // a caregiver's relationship lives on their invitation
        else if (child.ChildId != 0 && Relationships.Contains(relationship) == false) input.Remove("relationship");
        if (extra != null) input["_extra"] = extra;
        // Keep the owner's relationship when a caregiver edits the record.
        if (child.Family.UserId != me.Id && child.ProfileJson != null && Parse(child.ProfileJson)?["relationship"] is JsonNode owned)
            input["relationship"] = owned.DeepClone();
        child.ProfileJson = input.ToJsonString();

        if (child.Family.UserId == me.Id && Relationships.Contains(relationship))
        {
            var owner = await db.FamilyMembers.FirstOrDefaultAsync(m => m.FamilyId == child.FamilyId && m.UserId == me.Id);
            if (owner != null) owner.Relationship = relationship!;
        }

        await db.SaveChangesAsync();
        return Ok();
    }

    // Small per-child values: screening progress and the concern area picked by the parent.
    [HttpPost("child-extra")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveChildExtra([FromForm] string childId, [FromForm] string key, [FromForm] string? value)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (key is not ("screeningJourney" or "concernArea" or "activityProfile" or "playPreferences" or "dailyAssignments")) return BadRequest("Unknown value.");
        if (value is { Length: > 20000 }) return BadRequest("This value is too long.");

        var child = await db.Children.FirstOrDefaultAsync(c => c.ClientId == childId);
        if (child == null || !await families.CanAccessChildAsync(child.ChildId, me.Id)) return NotFound();

        var profile = Parse(child.ProfileJson ?? "{}") as JsonObject ?? new JsonObject();
        var extra = profile["_extra"] as JsonObject ?? new JsonObject();
        if (value == null) extra.Remove(key); else extra[key] = value;
        profile["_extra"] = extra;
        child.ProfileJson = profile.ToJsonString();
        child.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok();
    }

    // Concern check (screening-flow page) -> ConcernChecks table, one open record per child.
    [HttpPost("concern")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveConcern([FromForm] string childId, [FromForm] string? json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        var child = await db.Children.FirstOrDefaultAsync(c => c.ClientId == childId);
        if (child == null || !await families.CanAccessChildAsync(child.ChildId, me.Id)) return NotFound();

        var check = await db.ConcernChecks.Where(c => c.ChildId == child.ChildId).OrderByDescending(c => c.UpdatedAt).FirstOrDefaultAsync();
        if (json == null)
        {
            if (check != null) db.ConcernChecks.Remove(check);
            await db.SaveChangesAsync();
            return Ok();
        }
        if (Parse(json) is not JsonObject state) return BadRequest("The concern could not be read.");

        if (check == null)
        {
            check = new ConcernCheck { ChildId = child.ChildId, CreatedAt = DateTime.UtcNow };
            db.ConcernChecks.Add(check);
        }
        check.Topic = Trim(Str(state, "topic"), 100) ?? "not-chosen";
        check.ResultLevel = Trim(StrDeep(state, "result", "level") ?? Str(state, "level") ?? Str(state, "status"), 20) ?? "in-progress";
        check.WhatNoticed = StrDeep(state, "answers", "noticed") ?? StrDeep(state, "answers", "what") ?? StrDeep(state, "answers", "example");
        check.Onset = Trim(StrDeep(state, "answers", "onset") ?? StrDeep(state, "answers", "when"), 50);
        check.Context = Trim(StrDeep(state, "answers", "context"), 500);
        check.ReportedLoss = StrDeep(state, "answers", "loss") is "yes" or "true" || StrDeep(state, "answers", "change") == "Yes";
        check.AnswersJson = json;
        check.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok();
    }

    // ---------------- Account and caregiver profile (Settings page) ----------------

    [HttpPost("account")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAccount([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input || Str(input, "id") != me.Id) return BadRequest("Only your own account can be changed.");

        var name = Str(input, "fullName")?.Trim();
        if (!string.IsNullOrEmpty(name) && name.Length <= 100) me.FullName = name;
        var phone = Str(input, "phone")?.Trim();
        if (phone != null && phone.Length <= 30) me.PhoneNumber = phone;

        var email = Str(input, "email")?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(email) && email != me.Email)
        {
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email)) return BadRequest("Please enter a valid email address.");
            if (await userManager.FindByEmailAsync(email) != null) return BadRequest("This email is already used by another account.");
            await userManager.SetEmailAsync(me, email);
            await userManager.SetUserNameAsync(me, email);
        }

        var result = await userManager.UpdateAsync(me);
        if (!result.Succeeded) return BadRequest(string.Join(" ", result.Errors.Select(e => e.Description)));
        await signInManager.RefreshSignInAsync(me);
        return Ok();
    }

    [HttpPost("parent-profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveParentProfile([FromForm] string? json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (json != null && Parse(json) is not JsonObject) return BadRequest("The profile could not be read.");
        me.ProfileJson = json;
        if (json != null && Parse(json) is JsonObject p && Str(p, "language") is "ar" or "en") me.PreferredLanguage = Str(p, "language")!;
        await userManager.UpdateAsync(me);
        return Ok();
    }

    // ---------------- Caregiver invitations ----------------

    [HttpPost("invitation")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveInvitation([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The invitation could not be read.");
        var token = Str(input, "id");
        if (token == null || !ClientIdPattern().IsMatch(token)) return BadRequest("Invalid invitation id.");
        var status = Str(input, "status");
        var myEmail = (me.Email ?? "").ToLowerInvariant();

        var invitation = await db.FamilyInvitations.Include(i => i.Family).FirstOrDefaultAsync(i => i.Token == token);
        if (invitation == null)
        {
            if (status != "pending") return Ok();   // records the server creates itself are not accepted from the page
            var child = await db.Children.Include(c => c.Family).FirstOrDefaultAsync(c => c.ClientId == Str(input, "childId"));
            if (child == null || child.Family.UserId != me.Id) return BadRequest("This child is not linked to your account.");
            var invited = Str(input, "email")?.Trim().ToLowerInvariant();
            if (invited == null || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(invited)) return BadRequest("Please enter a valid email address.");
            if (invited == myEmail) return BadRequest("You cannot invite yourself.");
            var relationship = Str(input, "relationship");
            if (!Relationships.Contains(relationship)) return BadRequest("Please choose the relationship.");
            var now = DateTime.UtcNow;
            if (await db.FamilyInvitations.AnyAsync(i => i.ChildId == child.ChildId && i.Email == invited &&
                    (i.Status == "accepted" || (i.Status == "pending" && i.ExpiresAt > now))))
                return BadRequest("This person already has a pending or accepted invitation.");

            var group = Trim(Str(input, "groupId"), 64);
            // Several children in one invitation: one e-mail. At most 10 invitation e-mails a day from one account.
            var sendEmail = !(group != null && await db.FamilyInvitations.AnyAsync(i => i.GroupId == group && i.Email == invited && i.InvitedByUserId == me.Id))
                && await db.FamilyInvitations.CountAsync(i => i.InvitedByUserId == me.Id && i.Status != "accepted" && i.CreatedAt > now.AddDays(-1)) < 10;
            db.FamilyInvitations.Add(new FamilyInvitation
            {
                Token = token, GroupId = group, FamilyId = child.FamilyId, ChildId = child.ChildId,
                Email = invited, Relationship = relationship!, Status = "pending", InvitedByUserId = me.Id,
                CreatedAt = now, ExpiresAt = now.AddDays(7)
            });
            await db.SaveChangesAsync();
            logger.LogInformation("Invitation {Token} created for child {Child}.", token, child.ChildId);
            if (sendEmail)
            {
                var childName = AiAssistantService.FirstName(child);
                email.Queue(invited, "دعوة لمتابعة طفل على رفيق · You are invited to RAFIQ",
                    $"وصلتكم دعوة من {me.FullName} لمتابعة ملف {childName} على رفيق: النمو، الأنشطة والمواعيد بمكان واحد.",
                    $"{me.FullName} invited you to follow {childName}'s record on RAFIQ: growth, activities and appointments in one place.",
                    "فتح الدعوة", "Open invitation", "/Public/CaregiverInvitation?invite=" + token,
                    new Words("Sign in or register with this same email address. Once you accept, your access stays with no end date. If you do not know the sender, ignore this message.", "ادخلوا أو سجّلوا بنفس هاد الإيميل. بعد ما تقبلوا، المتابعة بتضل معكم بدون مدة. إذا ما بتعرفوا المرسل، تجاهلوا الرسالة."), true,
                    (new("Child", "الطفل"), new(childName, childName)), (new("Invited by", "الدعوة من"), new(me.FullName, me.FullName)),
                    (new("Accept before", "اقبلوها قبل"), Words.Date(DateOnly.FromDateTime(now.AddDays(7)), "d MMMM yyyy")));
            }
            return Ok();
        }

        if (status == invitation.Status) return Ok();
        var isOwner = invitation.Family.UserId == me.Id;
        var isInvitee = invitation.AcceptedUserId == me.Id || (invitation.AcceptedUserId == null && invitation.Email == myEmail);
        var expired = invitation.Status == "pending" && invitation.ExpiresAt <= DateTime.UtcNow;

        if (isOwner && ((status == "cancelled" && invitation.Status == "pending") || (status == "revoked" && invitation.Status == "accepted")))
        {
            invitation.Status = status!;
            invitation.RespondedAt = DateTime.UtcNow;
            if (status == "revoked" && invitation.AcceptedUserId != null) await RemoveMemberIfNoAccessLeftAsync(invitation);
        }
        else if (isInvitee && !isOwner && !expired && invitation.Status == "pending" && status is "accepted" or "declined")
        {
            await families.AnswerInvitationAsync(invitation, me, status == "accepted");
        }
        else if (isInvitee && Str(input, "relationship") is { } rel && Relationships.Contains(rel) && invitation.Status == "accepted")
        {
            invitation.Relationship = rel;   // a caregiver corrects their own relationship
        }
        else return BadRequest(expired ? "This invitation has expired." : "This invitation can't be changed.");

        await db.SaveChangesAsync();
        return Ok();
    }

    private async Task RemoveMemberIfNoAccessLeftAsync(FamilyInvitation revoked)
    {
        var userId = revoked.AcceptedUserId!;
        var stillLinked = await db.FamilyInvitations.AnyAsync(i => i.FamilyId == revoked.FamilyId && i.AcceptedUserId == userId &&
            i.Status == "accepted" && i.InvitationId != revoked.InvitationId);
        if (stillLinked) return;
        var member = await db.FamilyMembers.FirstOrDefaultAsync(m => m.FamilyId == revoked.FamilyId && m.UserId == userId && m.MemberRole != "owner");
        if (member != null) db.FamilyMembers.Remove(member);
        if (revoked.Family.BillingUserId == userId)
        {
            revoked.Family.BillingUserId = null;
            revoked.Family.BillingNote = "The previous billing manager left. Renewal was cancelled; paid benefits remain until expiry.";
            var active = await families.ActiveSubscriptionAsync(revoked.FamilyId);
            if (active != null) active.CancelAtPeriodEnd = true;
        }
    }

    // ---------------- Family, billing manager, subscription ----------------

    [HttpPost("family")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveFamily([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The family could not be read.");
        var family = await families.FindFamilyByClientIdAsync(Str(input, "id"));
        if (family == null || !await families.IsMemberAsync(family.FamilyId, me.Id)) return StatusCode(StatusCodes.Status403Forbidden, "Not allowed.");

        if (family.UserId == me.Id)
        {
            var name = Str(input, "name")?.Trim();
            if (!string.IsNullOrEmpty(name) && name.Length <= 100) family.Name = name;
            // The owner may take billing back; handing it to someone else goes through a billing transfer.
            if (Str(input, "billingOwnerId") == family.UserId) family.BillingUserId = null;
        }
        if (FamilyService.BillingUserId(family) == me.Id || family.UserId == me.Id)
        {
            if (input["billingPaused"] is JsonValue paused && paused.TryGetValue<bool>(out var p)) family.BillingPaused = p;
            if (input.ContainsKey("billingResetReason")) family.BillingNote = Trim(Str(input, "billingResetReason"), 300);
        }
        await db.SaveChangesAsync();
        return Ok();
    }

    [HttpPost("billing-transfer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBillingTransfer([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The request could not be read.");
        var clientId = Str(input, "id");
        if (clientId == null || !ClientIdPattern().IsMatch(clientId)) return BadRequest("Invalid request id.");
        var status = Str(input, "status");

        var transfer = await db.BillingTransfers.Include(t => t.Family).FirstOrDefaultAsync(t => t.ClientId == clientId);
        if (transfer == null)
        {
            var family = await families.FindFamilyByClientIdAsync(Str(input, "familyId"));
            if (family == null || status != "pending") return BadRequest("Billing request is unavailable.");
            if (FamilyService.BillingUserId(family) != me.Id || family.BillingPaused) return BadRequest("Only the billing manager can hand over billing.");
            var to = Str(input, "to");
            if (to == null || to == me.Id || !await families.IsMemberAsync(family.FamilyId, to)) return BadRequest("Choose another family member for billing.");

            foreach (var old in db.BillingTransfers.Where(t => t.FamilyId == family.FamilyId && t.Status == "pending"))
                old.Status = "cancelled";
            db.BillingTransfers.Add(new BillingTransfer { ClientId = clientId, FamilyId = family.FamilyId, FromUserId = me.Id, ToUserId = to, Status = "pending" });
        }
        else
        {
            if (transfer.Status != "pending" || status == "pending") return Ok();
            if (transfer.ToUserId == me.Id && status is "accepted" or "declined")
            {
                if (FamilyService.BillingUserId(transfer.Family) != transfer.FromUserId) return BadRequest("Billing invitation is unavailable.");
                transfer.Status = status!;
                transfer.RespondedAt = DateTime.UtcNow;
                if (status == "accepted")
                {
                    transfer.Family.BillingUserId = me.Id == transfer.Family.UserId ? null : me.Id;
                    transfer.Family.BillingPaused = false;
                }
            }
            else if (transfer.FromUserId == me.Id && status == "cancelled")
            {
                transfer.Status = "cancelled";
            }
            else return BadRequest("Billing invitation is unavailable.");
        }
        await db.SaveChangesAsync();
        return Ok();
    }

    // The page sends the family's plan record. Here it can only turn renewal on or off; buying Plus goes through CheckoutController.
    [HttpPost("membership")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMembership([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The plan could not be read.");
        var family = await families.FindFamilyByClientIdAsync(Str(input, "familyId"));
        if (family == null || !await families.IsMemberAsync(family.FamilyId, me.Id)) return StatusCode(StatusCodes.Status403Forbidden, "Not allowed.");
        if (FamilyService.BillingUserId(family) != me.Id || family.BillingPaused)
            return BadRequest("Only the billing manager can purchase or change the family plan.");

        var active = await families.ActiveSubscriptionAsync(family.FamilyId);
        var wantsPlus = Str(input, "plan") == "plus" && Str(input, "status") == "active";
        var cancel = input["cancelAtPeriodEnd"] is JsonValue c && c.TryGetValue<bool>(out var b) && b;

        if (active == null || active.Plan.MonthlyPrice == 0)
        {
            // Plus starts only through CliQ (JoPACC): CheckoutController records the subscription after payment.
            return wantsPlus ? BadRequest("Pay for RAFIQ Plus through CliQ first.") : Ok();
        }
        active.CancelAtPeriodEnd = cancel;   // renewal on/off; benefits stay until the end date
        await db.SaveChangesAsync();
        return Ok();
    }

    // ---------------- Appointments (request, cancel, new time, review; payment is in CheckoutController) ----------------

    [HttpPost("booking")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBooking([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The appointment could not be read.");
        var result = await bookings.ParentSaveAsync(me, input);
        if (result.Status != 200) logger.LogInformation("Booking change refused for {User}: {Message}", me.Id, result.Message);
        return result.Status == 200 ? Ok() : StatusCode(result.Status, result.Message);
    }

    // ---------------- Child records: health, growth, vaccinations, observations ----------------

    [HttpPost("child-record")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveChildRecord([FromForm] string kind, [FromForm] string childId, [FromForm] string json)
    {
        var (me, child, refused) = await OpenChildAsync(childId);
        if (refused != null) return refused;
        if (Parse(json) is not JsonObject input) return BadRequest("The record could not be read.");
        return Reply(await records.SaveRecordAsync(me!, child!, kind, input));
    }

    [HttpPost("milestones")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMilestones([FromForm] string childId, [FromForm] string json)
    {
        var (_, child, refused) = await OpenChildAsync(childId);
        if (refused != null) return refused;
        if (Parse(json) is not JsonObject input) return BadRequest("The milestones could not be read.");
        return Reply(await records.SaveMilestonesAsync(child!, input));
    }

    [HttpPost("report-followup")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveReportFollowUp([FromForm] string json)
    {
        if (Parse(json) is not JsonObject input) return BadRequest("The follow-up could not be read.");
        var (_, child, refused) = await OpenChildAsync(Str(input, "childId"));
        if (refused != null) return refused;
        return Reply(await records.SaveFollowUpAsync(child!, input));
    }

    // ---------------- Album (photos are files on the server, served by FilesController) ----------------

    [HttpPost("album-upload")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(16 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 16 * 1024 * 1024)]
    public async Task<IActionResult> UploadPhoto([FromForm] string childId, [FromForm] string? date, [FromForm] string? description, IFormFile? photo)
    {
        var (me, child, refused) = await OpenChildAsync(childId);
        if (refused != null) return refused;
        var (saved, result) = await records.UploadPhotoAsync(me!, child!, photo, date, description);
        return saved == null ? Reply(result) : Content(saved.ToJsonString(), "application/json");
    }

    [HttpPost("album-photo")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePhoto([FromForm] string id, [FromForm] string? title, [FromForm] string? date, [FromForm] string? description)
    {
        var photo = await db.AlbumPhotos.Include(p => p.Child).FirstOrDefaultAsync(p => p.ClientId == id);
        var (_, child, refused) = await OpenChildAsync(photo?.Child.ClientId);
        if (refused != null) return refused;
        return Reply(await records.UpdatePhotoAsync(photo!, child!, title, date, description));
    }

    [HttpPost("album-delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePhoto([FromForm] string id)
    {
        var photo = await db.AlbumPhotos.Include(p => p.Child).FirstOrDefaultAsync(p => p.ClientId == id);
        var (_, _, refused) = await OpenChildAsync(photo?.Child.ClientId);
        if (refused != null) return refused;
        await records.DeletePhotoAsync(photo!);
        return Ok();
    }

    // ---------------- Messages and ongoing follow-up with a specialist ----------------

    [HttpPost("thread")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartThread([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The conversation could not be read.");
        return Reply(await messaging.StartAsync(me, input));
    }

    [HttpPost("message")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendMessage([FromForm] string threadId, [FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The message could not be read.");
        return Reply(await messaging.SendAsync(me, null, threadId, input));
    }

    // The family's conversations as they are now. The open messages page asks every few seconds, so new messages show without a reload.
    [HttpGet("messages")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Messages(string? version)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        var (values, now) = await messaging.CurrentAsync(messaging.ForParent(me.Id));
        return version == now ? NoContent() : Json(new { version = now, values });
    }

    [HttpPost("thread-read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReadThread([FromForm] string threadId)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        return Reply(await messaging.MarkReadAsync(me, null, threadId));
    }

    [HttpPost("care")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeCare([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The follow-up request could not be read.");
        return Reply(await messaging.ChangeConnectionAsync(me, null, input));
    }

    // ---------------- Notifications ----------------

    [HttpPost("notification")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNotification([FromForm] string json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        if (Parse(json) is not JsonObject input) return BadRequest("The notification could not be read.");
        var r = await notices.SaveAsync(me, input);
        return r.Status == 200 ? Ok() : StatusCode(r.Status, r.Message);
    }

    [HttpPost("notification-preferences")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNotificationPreferences([FromForm] string? json)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        var r = await notices.SavePreferencesAsync(me, json);
        return r.Status == 200 ? Ok() : StatusCode(r.Status, r.Message);
    }

    // ---------------- Ask Rafiq (the assistant) ----------------

    // Returns the answer as JSON for the chat page: {answer, source, remaining, emergency}, and for something to do also
    // {cards, label, href}: the cards are Views/Parent/_RafiqCard.cshtml.
    // "answer" is null when no model could answer; the page then shows its built-in answer.
    [HttpPost("ai-ask")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AskAssistant([FromForm] string childId, [FromForm] string id, [FromForm] string replyId, [FromForm] string question,
        [FromServices] ParentActionsService actions)
    {
        var (me, child, refused) = await OpenChildAsync(childId);
        if (refused != null) return refused;
        ParentActionsService.Prepared? ready = null;
        var a = await assistant.AskAsync(me!, child!, id, replyId, question, HttpContext.RequestAborted, async text =>
        {
            ready = await actions.PrepareAsync(me!, child!, text, HttpContext.RequestAborted);
            return ready == null ? null : (ready.Text, ready.Kept);
        });
        if (a.Status != 200) return StatusCode(a.Status, a.Message);
        var body = new JsonObject { ["answer"] = a.Text, ["source"] = a.Source, ["remaining"] = a.Remaining, ["emergency"] = a.Emergency };
        if (ready != null)
        {
            var cards = "";
            foreach (var card in ready.Cards) cards += await RenderAsync("~/Views/Parent/_RafiqCard.cshtml", card);
            (body["cards"], body["label"], body["href"]) = (cards, ready.Label, ready.Href);
        }
        return Content(body.ToJsonString(), "application/json");
    }

    // The parent pressed the button of a card.
    [HttpPost("rafiq-do")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DoForParent([FromForm] string childId, [FromForm] string? kind, [FromForm] string? id, [FromForm] string? lang, [FromForm] string? text,
        [FromForm] string[]? pick, [FromForm] string? type, [FromForm] bool worry, [FromForm] string? day, [FromServices] ParentActionsService actions)
    {
        var (me, child, refused) = await OpenChildAsync(childId);
        if (refused != null) return refused;
        var done = await actions.DoAsync(me!, child!, kind, id, lang == "ar", text, pick ?? [], type, worry, day);
        return done.Status == 200 ? Json(new { done.Text, done.Label, done.Href }) : StatusCode(done.Status, done.Text);
    }

    // A partial view as text, to send with an answer.
    private async Task<string> RenderAsync(string path, object model)
    {
        var view = HttpContext.RequestServices.GetRequiredService<ICompositeViewEngine>().GetView(null, path, false).View!;
        await using var writer = new StringWriter();
        await view.RenderAsync(new ViewContext(ControllerContext, view, new ViewDataDictionary(ViewData) { Model = model }, TempData, writer, new HtmlHelperOptions()));
        return writer.ToString();
    }

    [HttpPost("ai-chat")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAssistantMessage([FromForm] string childId, [FromForm] string json)
    {
        var (me, child, refused) = await OpenChildAsync(childId);
        if (refused != null) return refused;
        if (Parse(json) is not JsonObject input) return BadRequest("The message could not be read.");
        var a = await assistant.SaveLocalAsync(me!, child!, input);
        return a.Status == 200 ? Ok() : StatusCode(a.Status, a.Message);
    }

    [HttpPost("ai-chat-clear")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearAssistantChat([FromForm] string childId)
    {
        var (me, child, refused) = await OpenChildAsync(childId);
        if (refused != null) return refused;
        await assistant.ClearAsync(me!, child!);
        return Ok();
    }

    private IActionResult Reply(MessagingService.Result r) => r.Status == 200 ? Ok() : StatusCode(r.Status, r.Message);

    // The signed-in caregiver and the child, if they may open it.
    private async Task<(ApplicationUser? Me, Child? Child, IActionResult? Refused)> OpenChildAsync(string? childClientId)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return (null, null, Unauthorized());
        var child = childClientId == null ? null : await db.Children.FirstOrDefaultAsync(c => c.ClientId == childClientId);
        if (child == null || !await families.CanAccessChildAsync(child.ChildId, me.Id))
            return (me, null, StatusCode(StatusCodes.Status403Forbidden, "Not allowed."));
        return (me, child, null);
    }

    private IActionResult Reply(ChildRecordService.Result r) => r.Status == 200 ? Ok() : StatusCode(r.Status, r.Message);

    // ---------------- helpers ----------------

    private static JsonNode? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        // Reading Count makes duplicate property names fail here (400) instead of later (500).
        try { var node = JsonNode.Parse(json); if (node is JsonObject o) _ = o.Count; return node; }
        catch (Exception e) when (e is System.Text.Json.JsonException or ArgumentException) { return null; }
    }

    private static string? Str(JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static string? StrDeep(JsonObject o, string key, string inner) =>
        o[key] is JsonObject child ? Str(child, inner) : null;

    private static string? Trim(string? value, int max) =>
        string.IsNullOrEmpty(value) ? value : value.Length <= max ? value : value[..max];
}
