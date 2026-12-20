using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class AiKnowledgeEntry
{
    [Key]
    public int EntryId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;
    [Required]
    public string Content { get; set; } = string.Empty;
    [Required]
    [MaxLength(30)]
    public string Audience { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    // Added (day 7b): the admin page's id and fields; DataJson keeps the rest of the page's record.
    [MaxLength(64)]
    public string? ClientId { get; set; }
    [MaxLength(60)]
    public string? Category { get; set; }
    [MaxLength(20)]
    public string? AgeGroup { get; set; }
    [MaxLength(200)]
    public string? SourceLabel { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? DataJson { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}
