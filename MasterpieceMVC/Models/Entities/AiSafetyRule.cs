using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class AiSafetyRule
{
    [Key]
    public int RuleId { get; set; }

    [Required]
    [MaxLength(2000)]
    public string TriggerText { get; set; } = string.Empty;
    [Required]
    public string Response { get; set; } = string.Empty;
    [Required]
    [MaxLength(20)]
    public string Severity { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    // Added (day 7b): the admin page's id, title and action; TriggerText holds one trigger phrase per line.
    [MaxLength(64)]
    public string? ClientId { get; set; }
    [MaxLength(200)]
    public string? Title { get; set; }
    [MaxLength(30)]
    public string? Action { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? DataJson { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}
