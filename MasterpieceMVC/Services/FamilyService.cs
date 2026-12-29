using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// One place for every "who may see / change this family or child" rule.
// Controllers never trust ids sent by the browser without asking this service first.
public class FamilyService(ApplicationDbContext db)
{
    public const string FamilyPrefix = "family_";

    // The page scripts call a family "family_<owner user id>" (one family per owner).
    public static string FamilyClientId(Family family) => FamilyPrefix + family.UserId;

    public Task<Family?> FindFamilyByClientIdAsync(string? clientId)
    {
        if (string.IsNullOrEmpty(clientId) || !clientId.StartsWith(FamilyPrefix)) return Task.FromResult<Family?>(null);
        var ownerId = clientId[FamilyPrefix.Length..];
        return db.Families.FirstOrDefaultAsync(f => f.UserId == ownerId);
    }

    public async Task<Family> GetOrCreateOwnFamilyAsync(ApplicationUser user)
    {
        var family = await db.Families.FirstOrDefaultAsync(f => f.UserId == user.Id);
        if (family != null) return family;

        family = new Family { Name = user.FullName + " family", UserId = user.Id };
        db.Families.Add(family);
        db.FamilyMembers.Add(new FamilyMember { Family = family, UserId = user.Id, Relationship = "parent", MemberRole = "owner" });
        await db.SaveChangesAsync();
        return family;
    }

    public async Task<bool> IsMemberAsync(int familyId, string userId) =>
        await db.Families.AnyAsync(f => f.FamilyId == familyId && f.UserId == userId) ||
        await db.FamilyMembers.AnyAsync(m => m.FamilyId == familyId && m.UserId == userId);

    /// <summary>The invited person accepts or declines. Accepting makes them a caregiver of the family. The caller saves.</summary>
    public async Task AnswerInvitationAsync(FamilyInvitation invitation, ApplicationUser me, bool accept)
    {
        invitation.Status = accept ? "accepted" : "declined";
        invitation.RespondedAt = DateTime.UtcNow;
        if (!accept) return;
        invitation.AcceptedUserId = me.Id;
        if (!await db.FamilyMembers.AnyAsync(m => m.FamilyId == invitation.FamilyId && m.UserId == me.Id) && !db.FamilyMembers.Local.Any(m => m.FamilyId == invitation.FamilyId && m.UserId == me.Id))
            db.FamilyMembers.Add(new FamilyMember { FamilyId = invitation.FamilyId, UserId = me.Id, Relationship = invitation.Relationship, MemberRole = "caregiver" });
    }

    /// <summary>The invitation of a link, with the ones sent in the same e-mail (one for each child).</summary>
    public async Task<List<FamilyInvitation>> InvitationsAsync(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 64) return [];
        var first = await db.FamilyInvitations.AsNoTracking().FirstOrDefaultAsync(i => i.Token == token);
        if (first == null) return [];
        return await db.FamilyInvitations.Include(i => i.Child).Include(i => i.Family).Include(i => i.InvitedBy)
            .Where(i => i.Token == token || (first.GroupId != null && i.GroupId == first.GroupId && i.Email == first.Email && i.InvitedByUserId == first.InvitedByUserId))
            .OrderBy(i => i.InvitationId).ToListAsync();
    }

    // Children this user may open: every child of a family they own, plus children shared with them by an accepted invitation.
    public IQueryable<Child> AccessibleChildren(string userId) =>
        db.Children.Where(c =>
            c.Family.UserId == userId ||
            db.FamilyInvitations.Any(i => i.ChildId == c.ChildId && i.Status == "accepted" && i.AcceptedUserId == userId));

    public Task<bool> CanAccessChildAsync(int childId, string userId) =>
        AccessibleChildren(userId).AnyAsync(c => c.ChildId == childId);

    // The primary caregiver manages a child (archive, restore, invite, revoke): the family owner,
    // or the linked caregiver an administrator assigned instead (Child.PrimaryManagerId).
    public Task<bool> CanManageChildAsync(int childId, string userId) =>
        db.Children.AnyAsync(c => c.ChildId == childId && (c.PrimaryManagerId == null ? c.Family.UserId == userId : c.PrimaryManagerId == userId));

    public static string PrimaryManagerId(Child child) => child.PrimaryManagerId ?? child.Family.UserId;

    public async Task<Subscription?> ActiveSubscriptionAsync(int familyId)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return await db.Subscriptions.Include(s => s.Plan)
            .Where(s => s.FamilyId == familyId && s.Status == "active" && (s.EndDate == null || s.EndDate >= today))
            .OrderByDescending(s => s.StartDate)
            .FirstOrDefaultAsync();
    }

    public async Task<int> MaxChildrenAsync(int familyId)
    {
        var active = await ActiveSubscriptionAsync(familyId);
        if (active != null) return active.Plan.MaxChildren;
        var free = await db.Plans.FirstOrDefaultAsync(p => p.MonthlyPrice == 0);
        return free?.MaxChildren ?? 1;
    }

    public Task<int> ActiveChildCountAsync(int familyId) =>
        db.Children.CountAsync(c => c.FamilyId == familyId && c.ArchivedAt == null);

    // The person who pays: the billing member if one accepted a transfer, otherwise the owner.
    public static string BillingUserId(Family family) => family.BillingUserId ?? family.UserId;
}
