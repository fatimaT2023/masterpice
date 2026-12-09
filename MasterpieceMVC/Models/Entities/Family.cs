using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Family
{
    [Key]
    public int FamilyId { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;

    // Added (day 3): billing can be handed to another family member.
    public string? BillingUserId { get; set; }
    [ForeignKey(nameof(BillingUserId))]
    public ApplicationUser? BillingUser { get; set; }
    public bool BillingPaused { get; set; }
    [MaxLength(300)]
    public string? BillingNote { get; set; }

    public ICollection<FamilyInvitation> Invitations { get; set; } = new List<FamilyInvitation>();
    public ICollection<BillingTransfer> BillingTransfers { get; set; } = new List<BillingTransfer>();

    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
    public ICollection<FamilyMember> FamilyMembers { get; set; } = new List<FamilyMember>();
    public ICollection<Child> Children { get; set; } = new List<Child>();
}
