using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class AdminAction
{
    [Key]
    public int ActionId { get; set; }

    [Required]
    [MaxLength(50)]
    public string ActionType { get; set; } = string.Empty;
    [MaxLength(500)]
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
    public int? SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist? Specialist { get; set; }

    // Added: the account the action was about (UserId is the administrator who did it), and its details.
    public string? TargetUserId { get; set; }
    [ForeignKey(nameof(TargetUserId))]
    public ApplicationUser? TargetUser { get; set; }
    public string? DetailsJson { get; set; }
}
