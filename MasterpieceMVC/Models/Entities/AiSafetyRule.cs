using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class AiSafetyRule
{
    [Key]
    public int RuleId { get; set; }

    [Required]
    [MaxLength(300)]
    public string TriggerText { get; set; } = string.Empty;
    [Required]
    public string Response { get; set; } = string.Empty;
    [Required]
    [MaxLength(20)]
    public string Severity { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}
