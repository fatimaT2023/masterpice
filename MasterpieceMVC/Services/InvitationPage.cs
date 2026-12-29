using MasterpieceMVC.Models.Entities;

namespace MasterpieceMVC.Services;

/// <summary>What the invitation page asks the reader to do.</summary>
public enum InvitationState { Missing, SignIn, OtherAccount, Answer, Accepted, Declined, Cancelled, Removed, Expired }

/// <summary>The page of an invitation link: who invites, to which children, and what this reader can do now.</summary>
public class InvitationPage
{
    public InvitationPage(List<FamilyInvitation> all, ApplicationUser? me, bool isParent)
    {
        (All, Me) = (all, me);
        Waiting = all.Where(i => i.Status == "pending" && i.ExpiresAt > DateTime.UtcNow).ToList();
        State = Read(isParent);
    }

    public List<FamilyInvitation> All { get; }
    public List<FamilyInvitation> Waiting { get; }
    public ApplicationUser? Me { get; }
    public InvitationState State { get; }

    public FamilyInvitation First => Waiting.FirstOrDefault() ?? All[0];
    public string Sender => First.InvitedBy.FullName;
    /// <summary>The person who sent the invitation opens their own link.</summary>
    public bool IsSender => Me != null && All.Any(i => i.InvitedByUserId == Me.Id || i.Family.UserId == Me.Id);

    public IEnumerable<Child> Children => (Waiting.Count > 0 ? Waiting : All).Select(i => i.Child).DistinctBy(c => c.ChildId);

    public Words Relationship => First.Relationship switch
    {
        "mother" => new("Mother", "الأم"), "father" => new("Father", "الأب"), "guardian" => new("Guardian", "ولي الأمر"), _ => new("Caregiver", "مقدّم رعاية")
    };

    /// <summary>1: open, 2: sign in, 3: accept, 4: all done.</summary>
    public int Step => State switch { InvitationState.Accepted => 4, InvitationState.Answer => 3, _ => 2 };

    private InvitationState Read(bool isParent)
    {
        if (All.Count == 0) return InvitationState.Missing;
        var mine = isParent && Me != null && !IsSender && (Waiting.Count > 0
            ? string.Equals(Me.Email, First.Email, StringComparison.OrdinalIgnoreCase)
            : All.Any(i => i.AcceptedUserId == Me.Id));
        if (Waiting.Count > 0) return mine ? InvitationState.Answer : Me == null ? InvitationState.SignIn : InvitationState.OtherAccount;
        return First.Status switch
        {
            "accepted" => InvitationState.Accepted, "declined" => InvitationState.Declined, "cancelled" => InvitationState.Cancelled,
            "revoked" => InvitationState.Removed, _ => InvitationState.Expired
        };
    }

    /// <summary>The reader is the one who accepted it, so the child can be opened from here.</summary>
    public bool CanOpen => State == InvitationState.Accepted && Me != null && All.Any(i => i.AcceptedUserId == Me.Id);
}
