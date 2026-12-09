using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

// Added (day 3): a parent invites another caregiver (e.g. a grandmother) by e-mail to share one child.
// The invited person may not have an account yet, so this cannot be a FamilyMember row until accepted.
public class FamilyInvitation
{
    [Key]
    public int InvitationId { get; set; }

    // Id used in the invitation link (?invite=...), unique.
    [Required]
    [MaxLength(64)]
    public string Token { get; set; } = string.Empty;

    // Several invitations sent together (one per child) share a group id.
    [MaxLength(64)]
    public string? GroupId { get; set; }

    [Required]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Relationship { get; set; } = "other";

    [Required]
    [MaxLength(20)]
    public string Permission { get; set; } = "contribute";

    // pending, accepted, declined, cancelled, revoked
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "pending";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(7);
    public DateTime? RespondedAt { get; set; }

    public int FamilyId { get; set; }
    [ForeignKey(nameof(FamilyId))]
    public Family Family { get; set; } = null!;

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;

    [Required]
    public string InvitedByUserId { get; set; } = string.Empty;
    [ForeignKey(nameof(InvitedByUserId))]
    public ApplicationUser InvitedBy { get; set; } = null!;

    public string? AcceptedUserId { get; set; }
    [ForeignKey(nameof(AcceptedUserId))]
    public ApplicationUser? AcceptedUser { get; set; }
}
