using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>
/// Every decision an administrator makes about a person: a specialist's application, an account, a child's main caregiver,
/// who pays for a family, an invitation. The pages (AdminController) and the page scripts (AdminDataController) use the same rules,
/// and each decision is kept in AdminActions.
/// </summary>
public partial class AdminPeopleService(ApplicationDbContext db, FamilyService families, NotificationService notices, EmailService email,
    UserManager<ApplicationUser> userManager, IWebHostEnvironment env, ILogger<AdminPeopleService> logger)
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

    /// <summary>Sends the person a link to choose a new password. The administrator never sees or sets it.</summary>
    public async Task<Result> SendPasswordLinkAsync(ApplicationUser admin, string? accountId)
    {
        if (await userManager.FindByIdAsync(accountId ?? "") is not { } user) return Result.Missing("The account no longer exists.", "هذا الحساب لم يعد موجودًا.");
        if (await userManager.IsInRoleAsync(user, AppRoles.Admin)) return Result.Bad("Administrator accounts cannot be changed here.", "لا يمكن تغيير حسابات المديرين من هنا.");
        if (user.Status == "inactive") return Result.Bad("This account is deactivated. Reactivate it first.", "هذا الحساب موقوف. أعد تفعيله أولًا.");
        var recent = DateTime.UtcNow.AddMinutes(-1);
        if (await db.AdminActions.AnyAsync(a => a.ActionType == "password-link-sent" && a.TargetUserId == user.Id && a.CreatedAt > recent))
            return Result.Bad("A link was sent a moment ago. Wait a minute before sending another.", "أُرسل رابط قبل لحظات. انتظر دقيقة قبل إرسال غيره.");
        var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await userManager.GeneratePasswordResetTokenAsync(user)));
        if (!await email.SendNowAsync(user.Email, "تغيير كلمة السر · Choose a new RAFIQ password",
                "أرسل لكم فريق رفيق رابطًا لاختيار كلمة سر جديدة. يعمل الرابط مرة واحدة ولمدة ساعة.",
                "The RAFIQ team sent you a link to choose a new password. It works once, for one hour.",
                "اختيار كلمة سر جديدة", "Choose a new password", $"/Account/ForgotPassword?uid={Uri.EscapeDataString(user.Id)}&token={token}",
                new Words("If you did not ask for it, ignore this message and your password stays the same.", "إذا لم تطلبوا ذلك، تجاهلوا الرسالة وتبقى كلمة السر كما هي.")))
            return Result.Bad("The email was not sent: the site's mail is not set up, or this address cannot receive mail.", "لم تُرسل الرسالة: بريد الموقع غير مُعدّ، أو أن هذا العنوان لا يستقبل البريد.");
        db.AdminActions.Add(new AdminAction { ActionType = "password-link-sent", UserId = admin.Id, TargetUserId = user.Id });
        await db.SaveChangesAsync();
        return Result.Done($"The password link was sent to {user.Email}. It works once, for one hour.", $"أُرسل رابط كلمة السر إلى {user.Email}. يعمل مرة واحدة ولمدة ساعة.");
    }

    /// <summary>An email someone of the team writes to a person. It leaves from the site's own address, and answers come back there.</summary>
    public async Task<Result> WriteAsync(ApplicationUser admin, string? accountId, string? subject, string? text)
    {
        if (await userManager.FindByIdAsync(accountId ?? "") is not { } user) return Result.Missing("The account no longer exists.", "هذا الحساب لم يعد موجودًا.");
        subject = subject?.ReplaceLineEndings(" ").Trim(); text = text?.Trim();
        if (subject is not { Length: >= 2 and <= 120 }) return Result.Bad("Write a subject, up to 120 characters.", "اكتب عنوانًا للرسالة، 120 حرفًا كحد أقصى.");
        if (text is not { Length: >= 5 and <= 3000 }) return Result.Bad("Write a message between 5 and 3000 characters.", "اكتب رسالة من 5 إلى 3000 حرف.");
        var recent = DateTime.UtcNow.AddMinutes(-1);
        if (await db.AdminActions.AnyAsync(a => a.ActionType == "email-sent" && a.TargetUserId == user.Id && a.Reason == subject && a.CreatedAt > recent))
            return Result.Bad("This message was sent a moment ago.", "أُرسلت هذه الرسالة قبل لحظات.");
        if (!await email.SendLetterAsync(user.Email, subject, text))
            return Result.Bad("The email was not sent: the site's mail is not set up, or this address cannot receive mail.", "لم تُرسل الرسالة: بريد الموقع غير مُعدّ، أو أن هذا العنوان لا يستقبل البريد.");
        db.AdminActions.Add(new AdminAction { ActionType = "email-sent", Reason = subject, UserId = admin.Id, TargetUserId = user.Id });
        await db.SaveChangesAsync();
        return Result.Done($"Your message was sent to {user.Email}.", $"أُرسلت رسالتك إلى {user.Email}.");
    }

    /// <summary>What would be lost with an account. Only an account with none of these can be deleted; the others are deactivated.</summary>
    public async Task<List<Words>> KeepsAsync(string userId)
    {
        var specialist = await db.Specialists.Where(s => s.UserId == userId).Select(s => (int?)s.SpecialistId).FirstOrDefaultAsync();
        var own = db.Families.Where(f => f.UserId == userId).Select(f => f.FamilyId);
        var keeps = new List<Words>();
        if (await db.Children.AnyAsync(c => own.Contains(c.FamilyId) || c.PrimaryManagerId == userId) || await db.FamilyInvitations.AnyAsync(i => i.AcceptedUserId == userId))
            keeps.Add(new("children's records", "سجلات أطفال"));
        if (await db.FamilyMembers.AnyAsync(m => m.UserId != userId && own.Contains(m.FamilyId)) || await db.FamilyMembers.AnyAsync(m => m.UserId == userId && !own.Contains(m.FamilyId))
            || await db.Families.AnyAsync(f => f.BillingUserId == userId && f.UserId != userId))
            keeps.Add(new("other people in the family", "أفراد آخرون في العائلة"));
        if (await db.Bookings.AnyAsync(b => b.UserId == userId || b.SpecialistId == specialist)) keeps.Add(new("sessions", "جلسات"));
        if (await db.Payments.AnyAsync(p => p.UserId == userId) || await db.PaymentAttempts.AnyAsync(p => p.UserId == userId || (p.FamilyId != null && own.Contains(p.FamilyId.Value)))) keeps.Add(new("payments", "دفعات"));
        if (await db.Messages.AnyAsync(m => m.UserId == userId) || await db.Conversations.AnyAsync(c => c.UserId == userId || c.SpecialistId == specialist)
            || await db.CareConnections.AnyAsync(c => c.UserId == userId || c.SpecialistId == specialist)) keeps.Add(new("conversations", "محادثات"));
        if (await db.SpecialistPosts.AnyAsync(p => p.SpecialistId == specialist) || await db.PostComments.AnyAsync(c => c.UserId == userId) || await db.Reviews.AnyAsync(r => r.UserId == userId))
            keeps.Add(new("posts, comments or reviews", "منشورات أو تعليقات أو تقييمات"));
        if (await db.SupportTickets.AnyAsync(t => t.UserId == userId) || await db.TicketMessages.AnyAsync(m => m.UserId == userId)) keeps.Add(new("support questions", "أسئلة للدعم"));
        if (await db.TeamMessages.AnyAsync(m => m.UserId == userId || m.SpecialistId == specialist)) keeps.Add(new("messages with the RAFIQ team", "رسائل مع فريق رفيق"));
        return keeps;
    }

    /// <summary>Deletes an account that holds nothing anyone else needs. Everything happens together or not at all.</summary>
    public async Task<Result> DeleteAccountAsync(ApplicationUser admin, string? accountId, string? typedEmail, string? reason)
    {
        if (await userManager.FindByIdAsync(accountId ?? "") is not { } user) return Result.Missing("The account no longer exists.", "هذا الحساب لم يعد موجودًا.");
        if (user.Id == admin.Id || await userManager.IsInRoleAsync(user, AppRoles.Admin))
            return Result.Bad("Administrator accounts cannot be changed here.", "لا يمكن تغيير حسابات المديرين من هنا.");
        if (!string.Equals(typedEmail?.Trim(), user.Email, StringComparison.OrdinalIgnoreCase))
            return Result.Bad("The email you typed does not match this account. Nothing was deleted.", "البريد الذي كتبته لا يطابق هذا الحساب. لم يُحذف شيء.");
        reason = reason?.Trim();
        if (!IsReason(reason)) return ReasonMissing;
        if ((await KeepsAsync(user.Id)).Count > 0)
            return Result.Bad("This account holds records that must stay. Deactivate it instead.", "في هذا الحساب سجلات يجب أن تبقى. أوقفه بدلًا من حذفه.");

        var id = user.Id;
        var specialist = await db.Specialists.Where(s => s.UserId == id).Select(s => (int?)s.SpecialistId).FirstOrDefaultAsync();
        var own = await db.Families.Where(f => f.UserId == id).Select(f => f.FamilyId).ToListAsync();
        await using var change = await db.Database.BeginTransactionAsync();
        try
        {
            await db.AiChatMessages.Where(m => m.UserId == id).ExecuteDeleteAsync();
            await db.Notifications.Where(n => n.UserId == id).ExecuteDeleteAsync();
            await db.PostReactions.Where(r => r.UserId == id).ExecuteDeleteAsync();
            await db.BillingTransfers.Where(t => t.FromUserId == id || t.ToUserId == id || own.Contains(t.FamilyId)).ExecuteDeleteAsync();
            await db.FamilyInvitations.Where(i => i.InvitedByUserId == id || own.Contains(i.FamilyId)).ExecuteDeleteAsync();
            await db.Subscriptions.Where(s => own.Contains(s.FamilyId)).ExecuteDeleteAsync();
            await db.FamilyMembers.Where(m => m.UserId == id || own.Contains(m.FamilyId)).ExecuteDeleteAsync();
            await db.Families.Where(f => f.UserId == id).ExecuteDeleteAsync();
            // Earlier decisions stay in the log, without the person.
            await db.AdminActions.Where(a => a.TargetUserId == id || (specialist != null && a.SpecialistId == specialist))
                .ExecuteUpdateAsync(a => a.SetProperty(x => x.TargetUserId, (string?)null).SetProperty(x => x.SpecialistId, (int?)null));
            if (specialist != null)
            {
                await db.SpecialistAvailabilities.Where(x => x.SpecialistId == specialist).ExecuteDeleteAsync();
                await db.SpecialistCredentials.Where(x => x.SpecialistId == specialist).ExecuteDeleteAsync();
                await db.SpecialistLanguages.Where(x => x.SpecialistId == specialist).ExecuteDeleteAsync();
                await db.SpecialistSupportAreas.Where(x => x.SpecialistId == specialist).ExecuteDeleteAsync();
                await db.Specialists.Where(x => x.SpecialistId == specialist).ExecuteDeleteAsync();
            }
            db.AdminActions.Add(new AdminAction { ActionType = "account-deleted", Reason = reason, UserId = admin.Id });
            await db.SaveChangesAsync();
            var gone = await userManager.DeleteAsync(user);
            if (!gone.Succeeded) throw new DbUpdateException("The account was not deleted.");
            await change.CommitAsync();
        }
        catch (Exception e) when (e is DbUpdateException or Microsoft.Data.SqlClient.SqlException)
        {
            await change.RollbackAsync();
            logger.LogWarning(e, "Account {User} could not be deleted.", id);
            return Result.Bad("This account is still used somewhere, so nothing was deleted. Deactivate it instead.", "ما زال هذا الحساب مستخدمًا في مكان ما، فلم يُحذف شيء. أوقفه بدلًا من حذفه.");
        }
        // The specialist's own documents and pictures leave with the account.
        if (specialist != null)
            foreach (var part in new[] { "credentials", "posts" })
                if (Path.Combine(env.ContentRootPath, "App_Data", part, specialist.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)) is var folder && Directory.Exists(folder))
                    try { Directory.Delete(folder, true); } catch (IOException e) { logger.LogWarning(e, "Files of specialist {Id} were left behind.", specialist); }
        logger.LogInformation("Account {User} deleted by {Admin}.", id, admin.Id);
        return Result.Done("The account is deleted.", "حُذف الحساب.");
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

    public const int MostInvitations = 50;
    [GeneratedRegex(@"[^\s<>,;()""'،؛]+@[^\s<>,;()""'،؛]+")] private static partial Regex Address();

    /// <summary>One person of a list to invite, and what stops the invitation. Before: when they were last invited.</summary>
    public record Invitee(string Name, string Email, Words? Why = null, DateTime? Before = null) { public bool Ready => Why == null; }

    /// <summary>Reads a list, one person on each line (an email, with the name beside it if they like), and says who can be invited. Sends nothing.</summary>
    public async Task<List<Invitee>> CheckInvitesAsync(string? list)
    {
        var found = new List<Invitee>();
        foreach (var line in (list ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var emails = Address().Matches(line);
            if (emails.Count == 0)
            {
                var (who, wrong) = line.IndexOf('<') is > 0 and var cut ? (line[..cut].Trim(), line[(cut + 1)..].Trim(' ', '>')) : ("", line);
                found.Add(new(Clip(who, 100)!, Clip(wrong, 60)!, line.Contains('@') ? new("not a valid email", "بريد غير صحيح") : new("no email", "بلا بريد")));
                continue;
            }
            // A name belongs to an email only when the line holds one email.
            var name = emails.Count == 1 ? line.Replace(emails[0].Value, "").Trim(' ', ',', ';', '<', '>', '(', ')', '-', ':', '"', '\t', '،', '؛') : "";
            foreach (Match m in emails)
            {
                var email = m.Value.TrimEnd('.');
                var right = email.Length <= 254 && System.Net.Mail.MailAddress.TryCreate(email, out var parsed) && parsed.Address == email && parsed.Host.Contains('.');
                found.Add(new(Clip(name, 100)!, right ? email : Clip(email, 60)!, right ? null : new("not a valid email", "بريد غير صحيح")));
            }
        }
        found = found.DistinctBy(p => p.Email.ToLowerInvariant()).ToList();

        var asked = found.Where(p => p.Ready).Select(p => p.Email).ToList();
        var keys = asked.Select(e => userManager.NormalizeEmail(e)).ToList();
        var known = (await db.Users.AsNoTracking().Where(u => keys.Contains(u.NormalizedEmail)).Select(u => new { u.NormalizedEmail, u.Status }).ToListAsync()).ToLookup(u => u.NormalizedEmail);
        var before = (await db.AdminActions.AsNoTracking().Where(x => (x.ActionType == "parent-invited" || x.ActionType == "specialist-invited") && x.Reason != null && asked.Contains(x.Reason))
            .Select(x => new { x.Reason, x.CreatedAt }).ToListAsync()).ToLookup(x => x.Reason!, StringComparer.OrdinalIgnoreCase);
        return found.Select(p =>
        {
            if (!p.Ready) return p;
            if (known[userManager.NormalizeEmail(p.Email)].FirstOrDefault() is { } account) return p with { Why = account.Status == "inactive" ? new("has a deactivated account", "لديه حساب موقوف") : new("already has an account", "لديه حساب بالفعل") };
            DateTime? last = before[p.Email].Any() ? before[p.Email].Max(x => x.CreatedAt) : null;
            return p with { Before = last, Why = last > DateTime.UtcNow.AddMinutes(-10) ? new("invited a moment ago", "دُعي قبل قليل") : null };
        }).ToList();
    }

    /// <summary>Invites the people of a list, as parents or as specialists. The list is checked again here, whatever the review page showed.</summary>
    public async Task<Result> InviteAsync(ApplicationUser admin, string? role, string? list)
    {
        var specialist = role == "specialist";
        var people = await CheckInvitesAsync(list);
        if (people.Count == 0) return Result.Bad("Write at least one email.", "اكتب بريدًا واحدًا على الأقل.");
        if (people.Count(p => p.Ready) > MostInvitations) return Result.Bad($"Invite up to {MostInvitations} people at a time. Nothing was sent.", $"ادعُ {MostInvitations} شخصًا كحد أقصى في المرة الواحدة. لم يُرسل شيء.");

        var sent = new List<string>();
        var skipped = people.Where(p => !p.Ready).Select(p => (Who: p.Email, Why: p.Why!)).ToList();
        foreach (var (name, address) in people.Where(p => p.Ready).Select(p => (p.Name, p.Email)))
        {
            var hello = (English: name == "" ? "Hello" : "Hello " + name, Arabic: name == "" ? "مرحبًا" : "مرحبًا " + name);
            var queued = specialist
                ? email.Queue(address, "دعوة للانضمام إلى أخصائيي رفيق · Join RAFIQ as a specialist",
                    $"{hello.Arabic}، ندعوكم للانضمام إلى رفيق كأخصائي. أنشئوا حسابكم، ثم أكملوا ملفكم المهني وأرفقوا وثائقكم ليراجعها فريقنا.",
                    $"{hello.English}, you are invited to join RAFIQ as a specialist. Create your account, then complete your professional profile and add your documents for our team to review.",
                    "إنشاء حساب أخصائي", "Create a specialist account", "/Account/Register?role=specialist", picture: true)
                : email.Queue(address, "دعوة للانضمام إلى رفيق · Your invitation to RAFIQ",
                    $"{hello.Arabic}، ندعوكم للانضمام إلى رفيق. أنشئوا حسابكم واختاروا كلمة السر بأنفسكم.",
                    $"{hello.English}, you are invited to join RAFIQ. Create your account and choose your own password.",
                    "إنشاء حساب", "Create an account", "/Account/Register?role=parent", picture: true);
            if (!queued) { skipped.Add((address, new("the email could not be sent", "تعذّر إرسال الرسالة"))); continue; }
            db.AdminActions.Add(new AdminAction { ActionType = specialist ? "specialist-invited" : "parent-invited", Reason = address, UserId = admin.Id });
            sent.Add(address);
        }
        await db.SaveChangesAsync();

        string Left(bool arabic) => string.Join(arabic ? "، " : ", ", skipped.Take(5).Select(x => $"{x.Who} ({(arabic ? x.Why.Arabic : x.Why.English)})"))
            + (skipped.Count > 5 ? arabic ? $" و{skipped.Count - 5} غيرهم" : $" and {skipped.Count - 5} more" : "");
        if (sent.Count == 0) return Result.Bad($"Nothing was sent: {Left(false)}.", $"لم يُرسل شيء: {Left(true)}.");
        var (en, ar) = sent.Count == 1 ? ($"The invitation is on its way to {sent[0]}.", $"الدعوة في طريقها إلى {sent[0]}.") : ($"{sent.Count} invitations are on their way.", $"الدعوات في طريقها. عددها: {sent.Count}.");
        return skipped.Count == 0 ? Result.Done(en, ar) : Result.Done($"{en} Not sent: {Left(false)}.", $"{ar} لم تُرسل إلى: {Left(true)}.");
    }
}
