using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

// Added (day 3): the billing manager asks another family member to take over the subscription.
// Nothing changes until the other member accepts.
public class BillingTransfer
{
    [Key]
    public int TransferId { get; set; }

    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;

    // pending, accepted, declined, cancelled
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "pending";

    public bool AdminRequested { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAt { get; set; }

    public int FamilyId { get; set; }
    [ForeignKey(nameof(FamilyId))]
    public Family Family { get; set; } = null!;

    [Required]
    public string FromUserId { get; set; } = string.Empty;
    [ForeignKey(nameof(FromUserId))]
    public ApplicationUser FromUser { get; set; } = null!;

    [Required]
    public string ToUserId { get; set; } = string.Empty;
    [ForeignKey(nameof(ToUserId))]
    public ApplicationUser ToUser { get; set; } = null!;
}
