using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>
/// Every decision an administrator makes about a person: a specialist's application, an account, a child's main caregiver,
/// who pays for a family, an invitation. The pages (AdminController) and the page scripts (AdminDataController) use the same rules,
/// and each decision is kept in AdminActions.
/// </summary>
public class AdminPeopleService(ApplicationDbContext db, FamilyService families, NotificationService notices, EmailService email,
    UserManager<ApplicationUser> userManager, ILogger<AdminPeopleService> logger)
{
    /// <summary>What happened, in both languages.</summary>
    public record Result(int Status, string English, string Arabic)
    {
        public bool Ok => Status == 200;
        public static Result Done(string english = "", string arabic = "") => new(200, english, arabic);
        public static Result Bad(string english, string arabic) => new(400, english, arabic);
        public static Result Missing(string english, string arabic) => new(404, english, arabic);
    }

    /// <summary>What an administrator confirms before approving a specialist. The keys are stored in Specialist.ReviewJson.</summary>
    public static readonly (string Key, Words Text)[] Checks =
    [
        ("identity", new("The name matches the documents", "الاسم مطابق للوثائق")),
        ("qualification", new("The qualification fits the specialty", "المؤهل مناسب للتخصص")),
        ("license", new("The license was checked with the issuer", "جرى التحقق من الترخيص لدى الجهة المصدرة")),
        ("contact", new("Contact details and experience were checked", "جرى التحقق من بيانات التواصل والخبرة"))
    ];

    private static readonly Result ReasonMissing = Result.Bad("Enter a reason between 5 and 500 characters.", "اكتب سببًا من 5 إلى 500 حرف.");
    private static bool IsReason(string? s) => s is { Length: >= 5 and <= 500 };
    private static string? Clip(string? s, int max) => s?.Length > max ? s[..max] : s;

    // ================= specialists =================

    public async Task<Result> DecideAsync(ApplicationUser admin, string? id, string? status, string? reason, JsonObject? checklist, string? evidence)
    {
        var specialist = await db.Specialists.Include(s => s.User).FirstOrDefaultAsync(s => s.ClientId == id);
        if (specialist == null) return Result.Missing("This specialist no longer exists.", "هذا الأخصائي لم يعد موجودًا.");
        var from = specialist.VerificationStatus;
        if (status == from) return Result.Done("Nothing changed.", "لم يتغير شيء.");
        var review = SpecialistDirectory.ParseObject(specialist.ReviewJson);
        var now = DateTime.UtcNow;
        reason = reason?.Trim();
        var name = specialist.User.FullName;
        Result done;

        switch (status)
        {
            case "approved" when from is "pending" or "needs_changes" or "rejected":
                // Approval needs the four checks and a note of what was verified.
                evidence = evidence?.Trim() ?? "";
                if (checklist == null || checklist.Count < 4 || checklist.Any(c => c.Value is not JsonValue v || !v.TryGetValue<bool>(out var yes) || !yes))
                    return Result.Bad("Complete all four verification items first.", "أكمل بنود التحقق الأربعة أولًا.");
                if (evidence.Length < 10) return Result.Bad("Add verification notes (at least 10 characters).", "اكتب ما تحققت منه (10 أحرف على الأقل).");
                review["reviewChecklist"] = checklist.DeepClone();
                review["reviewEvidence"] = Clip(evidence, 1000);
                specialist.ApprovedAt = now;
                reason = evidence;
                done = Result.Done($"{name} is approved. Families can find them now.", $"اعتُمد {name}. يمكن للعائلات العثور عليه الآن.");
                break;
            case "approved" when from == "suspended":
                review["reactivatedAt"] = now.ToString("o");
                review.Remove("suspendedAt");
                review.Remove("suspensionReason");
                reason = "Reactivated";
                done = Result.Done($"{name} is active again.", $"عاد {name} إلى العمل.");
                break;
            case "rejected" when from is "pending" or "needs_changes":
                if (!IsReason(reason)) return ReasonMissing;
                review["rejectionReason"] = reason;
                review["rejectedAt"] = now.ToString("o");
                specialist.ApprovedAt = null;
                done = Result.Done($"The application of {name} is rejected.", $"رُفض طلب {name}.");
                break;
            case "needs_changes" when from == "pending":
                if (!IsReason(reason)) return ReasonMissing;
                review["changesRequestReason"] = reason;
                review["changesRequestedAt"] = now.ToString("o");
                done = Result.Done($"{name} will see your request after signing in.", $"سيرى {name} طلبك عند تسجيل الدخول.");
                break;
            case "suspended" when from == "approved":
                if (!IsReason(reason)) return ReasonMissing;
                review["suspensionReason"] = reason;
                review["suspendedAt"] = now.ToString("o");
                done = Result.Done($"{name} is suspended.", $"أُوقف {name}.");
                break;
            default:
                return Result.Bad("This status change is not allowed.", "هذا التغيير غير مسموح.");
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
            ActionType = "specialist-" + status, Reason = Clip(reason, 500), UserId = admin.Id,
            SpecialistId = specialist.SpecialistId, TargetUserId = specialist.UserId, CreatedAt = now
        });
        await db.SaveChangesAsync();
        logger.LogInformation("Specialist {Id}: {From} -> {To} by {Admin}.", specialist.SpecialistId, from, status, admin.Id);
        return done;
    }

    // ================= accounts =================

    /// <param name="caregivers">Child id → the caregiver who becomes the main one instead of this person.</param>
    /// <param name="payers">Family id → the member who is asked to take over its payments.</param>
    public async Task<Result> SetAccountAsync(ApplicationUser admin, string? accountId, string? status, string? reason,
        Dictionary<string, string>? caregivers = null, Dictionary<string, string>? payers = null)
    {
        var user = await userManager.FindByIdAsync(accountId ?? "")
                   ?? (await db.Specialists.Include(s => s.User).FirstOrDefaultAsync(s => s.ClientId == accountId))?.User;
        if (user == null) return Result.Missing("The account no longer exists.", "هذا الحساب لم يعد موجودًا.");
        if (user.Id == admin.Id || await userManager.IsInRoleAsync(user, AppRoles.Admin))
            return Result.Bad("Administrator accounts cannot be changed here.", "لا يمكن تغيير حسابات المديرين من هنا.");
        if (status is not ("active" or "inactive")) return Result.Bad("Unknown status.", "حالة غير معروفة.");
        reason = reason?.Trim();
        if (!IsReason(reason)) return ReasonMissing;
        if (user.Status == status) return Result.Done("Nothing changed.", "لم يتغير شيء.");

        // Check every replacement before anything changes.
        var children = status == "inactive" ? await ManagedChildrenAsync(user.Id) : [];
        var managed = status == "inactive"
            ? await db.Families.Where(f => f.BillingUserId == user.Id || (f.BillingUserId == null && f.UserId == user.Id)).ToListAsync() : [];
        foreach (var child in children)
            if (caregivers?.GetValueOrDefault(child.ClientId) is { Length: > 0 } to && (to == user.Id || !await CanCareAsync(child, to))) return NotLinked;
        foreach (var family in managed)
            if (payers?.GetValueOrDefault(FamilyService.FamilyClientId(family)) is { Length: > 0 } to && (to == user.Id || !await CanPayAsync(family, to))) return NotMember;

        await using var change = await db.Database.BeginTransactionAsync();
        user.Status = status;
        await userManager.UpdateAsync(user);
        // A new security stamp ends the person's open sessions (checked every minute, see Program.cs).
        await userManager.UpdateSecurityStampAsync(user);

        var impact = new JsonObject();
        var asked = new List<(string To, Family Family)>();
        if (status == "inactive")
        {
            // Families whose billing this person manages: pause billing, stop renewal, cancel pending hand-overs.
            var paused = new JsonArray();
            foreach (var family in managed)
            {
                var id = FamilyService.FamilyClientId(family);
                family.BillingPaused = true;
                family.BillingNote = "Billing is paused because its manager is inactive. Paid benefits remain available.";
                var active = await families.ActiveSubscriptionAsync(family.FamilyId);
                if (active != null) active.CancelAtPeriodEnd = true;
                await CancelPendingAsync(family.FamilyId);
                if (payers?.GetValueOrDefault(id) is { Length: > 0 } to) { db.BillingTransfers.Add(Handover(family, to)); asked.Add((to, family)); }
                paused.Add(id);
            }
            impact["families"] = paused;

            // Children this person was responsible for: the chosen caregiver takes over, otherwise the child waits for an administrator.
            var held = new JsonArray();
            foreach (var child in children)
            {
                if (caregivers?.GetValueOrDefault(child.ClientId) is { Length: > 0 } to)
                {
                    child.PrimaryManagerId = to == child.Family.UserId ? null : to;
                    child.ResponsibilityHold = false;
                    db.AdminActions.Add(CaregiverAction(admin, child, to, reason!));
                }
                else { child.ResponsibilityHold = true; held.Add(child.ClientId); }
            }
            impact["children"] = held;
        }

        var role = await userManager.IsInRoleAsync(user, AppRoles.Specialist) ? "specialist" : "parent";
        db.AdminActions.Add(new AdminAction
        {
            ActionType = status == "inactive" ? "account-deactivated" : "account-reactivated",
            Reason = reason, UserId = admin.Id, TargetUserId = user.Id,
            DetailsJson = new JsonObject { ["role"] = role, ["email"] = user.Email, ["impact"] = impact }.ToJsonString()
        });
        await db.SaveChangesAsync();
        foreach (var (to, family) in asked) await TellPayerAsync(to, family);
        await change.CommitAsync();
        logger.LogInformation("Account {User} set to {Status} by {Admin}.", user.Id, status, admin.Id);
        return status == "inactive"
            ? Result.Done($"{user.FullName}'s account is deactivated. The records are kept.", $"أُوقف حساب {user.FullName}. السجلات محفوظة.")
            : Result.Done($"{user.FullName} can sign in again.", $"يمكن لـ {user.FullName} تسجيل الدخول من جديد.");
    }

    /// <summary>Children (not archived) this person is the main caregiver of.</summary>
    public Task<List<Child>> ManagedChildrenAsync(string userId) => db.Children.Include(c => c.Family)
        .Where(c => c.ArchivedAt == null && (c.PrimaryManagerId == userId || (c.PrimaryManagerId == null && c.Family.UserId == userId))).ToListAsync();

    // ================= a child's main caregiver =================

    private static readonly Result NotLinked = Result.Bad("Choose an active caregiver already linked to this child.", "اختر مقدّم رعاية فعّالًا ومرتبطًا بهذا الطفل.");
    private static readonly Result NotMember = Result.Bad("Choose an active member of this family.", "اختر فردًا فعّالًا من هذه العائلة.");

    // The family owner, or someone who accepted an invitation for this child; active, and not an administrator.
    private async Task<bool> CanCareAsync(Child child, string to)
    {
        var person = await userManager.FindByIdAsync(to);
        return person != null && person.Status != "inactive" && !await userManager.IsInRoleAsync(person, AppRoles.Admin)
            && (child.Family.UserId == to || await db.FamilyInvitations.AnyAsync(i => i.ChildId == child.ChildId && i.Status == "accepted" && i.AcceptedUserId == to));
    }

    private static AdminAction CaregiverAction(ApplicationUser admin, Child child, string to, string reason) => new()
    {
        ActionType = "primary-caregiver-assigned", Reason = reason, UserId = admin.Id, TargetUserId = to,
        DetailsJson = new JsonObject { ["childId"] = child.ClientId, ["to"] = to }.ToJsonString()
    };

    public async Task<Result> SetCaregiverAsync(ApplicationUser admin, string? childId, string? to, string? reason)
    {
        reason = reason?.Trim();
        if (!IsReason(reason)) return ReasonMissing;
        var child = await db.Children.Include(c => c.Family).FirstOrDefaultAsync(c => c.ClientId == childId);
        if (child == null) return Result.Missing("This child profile no longer exists.", "ملف هذا الطفل لم يعد موجودًا.");
        if (string.IsNullOrEmpty(to) || !await CanCareAsync(child, to)) return NotLinked;
        child.PrimaryManagerId = to == child.Family.UserId ? null : to;
        child.ResponsibilityHold = false;
        child.UpdatedAt = DateTime.UtcNow;
        db.AdminActions.Add(CaregiverAction(admin, child, to, reason!));
        await db.SaveChangesAsync();
        return Result.Done("The main caregiver is saved.", "حُفظ مقدّم الرعاية الرئيسي.");
    }

    // ================= who pays for a family =================

    private async Task<bool> CanPayAsync(Family family, string to) =>
        await families.IsMemberAsync(family.FamilyId, to) && await userManager.FindByIdAsync(to) is { } person && person.Status != "inactive";

    private static BillingTransfer Handover(Family family, string to) => new()
    {
        ClientId = Guid.NewGuid().ToString(), FamilyId = family.FamilyId, FromUserId = FamilyService.BillingUserId(family), ToUserId = to, Status = "pending", AdminRequested = true
    };

    private async Task CancelPendingAsync(int familyId)
    {
        foreach (var t in await db.BillingTransfers.Where(t => t.FamilyId == familyId && t.Status == "pending").ToListAsync()) t.Status = "cancelled";
    }

    private Task TellPayerAsync(string to, Family family) => notices.ForUserAsync(to, "subscription", "Billing transfer requested",
        "An administrator requested your acceptance of family billing responsibility.", "Subscription?family=" + Uri.EscapeDataString(FamilyService.FamilyClientId(family)));

    /// <summary>Asks a member to manage the family's payments. Nothing changes until that person accepts.</summary>
    public async Task<Result> AskPayerAsync(ApplicationUser admin, string? familyId, string? to, string? reason)
    {
        reason = reason?.Trim();
        if (!IsReason(reason)) return ReasonMissing;
        var family = await families.FindFamilyByClientIdAsync(familyId);
        if (family == null) return Result.Missing("This family no longer exists.", "هذه العائلة لم تعد موجودة.");
        if (string.IsNullOrEmpty(to) || !await CanPayAsync(family, to)) return NotMember;
        await CancelPendingAsync(family.FamilyId);
        db.BillingTransfers.Add(Handover(family, to));
        db.AdminActions.Add(new AdminAction
        {
            ActionType = "billing-transfer-requested", Reason = reason, UserId = admin.Id, TargetUserId = to,
            DetailsJson = new JsonObject { ["familyId"] = familyId, ["to"] = to }.ToJsonString()
        });
        await db.SaveChangesAsync();
        await TellPayerAsync(to, family);
        return Result.Done("The request is sent. It takes effect when they accept.", "أُرسل الطلب. يسري عندما يوافق.");
    }

    // ================= invitations =================

    public async Task<Result> InviteAsync(ApplicationUser admin, string? name, string? address)
    {
        name = name?.Trim(); address = address?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100) return Result.Bad("Write the parent's name.", "اكتب اسم وليّ الأمر.");
        if (address is not { Length: <= 254 } || !System.Net.Mail.MailAddress.TryCreate(address, out var parsed) || parsed.Address != address)
            return Result.Bad("Write a valid email address.", "اكتب بريدًا إلكترونيًا صحيحًا.");
        if (await userManager.FindByEmailAsync(address) is { } known)
            return known.Status == "inactive"
                ? Result.Bad("This account exists and is inactive. Reactivate it instead.", "هذا الحساب موجود وموقوف. أعد تفعيله بدلًا من الدعوة.")
                : Result.Bad("This person already has an account.", "لدى هذا الشخص حساب بالفعل.");
        if (!email.Queue(address, "دعوة للانضمام إلى رفيق · Your invitation to RAFIQ",
                $"مرحبًا {name}، ندعوكم للانضمام إلى رفيق. أنشئوا حسابكم واختاروا كلمة السر بأنفسكم.",
                $"Hello {name}, you are invited to join RAFIQ. Create your account and choose your own password.",
                "إنشاء حساب", "Create an account", "/Account/Register?role=parent"))
            return Result.Bad("The email was not sent: the site's mail is not set up, or this address cannot receive mail.", "لم تُرسل الرسالة: بريد الموقع غير مُعدّ، أو أن هذا العنوان لا يستقبل البريد.");
        db.AdminActions.Add(new AdminAction { ActionType = "parent-invited", Reason = Clip(address, 500), UserId = admin.Id });
        await db.SaveChangesAsync();
        return Result.Done($"The invitation is on its way to {address}.", $"الدعوة في طريقها إلى {address}.");
    }
}
