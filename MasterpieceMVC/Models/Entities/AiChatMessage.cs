using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class AiChatMessage
{
    [Key]
    public int AiMessageId { get; set; }

    [Required]
    [MaxLength(20)]
    public string Sender { get; set; } = string.Empty;
    [Required]
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(64)]
    public string? ClientId { get; set; }

    // Which model answered (or "rules" for the built-in answers); empty for the parent's own questions.
    [MaxLength(80)]
    public string? Source { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
    public int? ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child? Child { get; set; }
}
