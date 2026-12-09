using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class HealthNote
{
    [Key]
    public int HealthNoteId { get; set; }

    // The id the page scripts use for this note.
    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;
    // Extra details the pages keep with the record (who added it, age at the time ...).
    public string? DataJson { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    // Removed by the family (can be restored), not erased.
    public DateTime? DeletedAt { get; set; }


    public DateOnly NoteDate { get; set; }
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;
    public string? Details { get; set; }
    [Required]
    [MaxLength(30)]
    public string Category { get; set; } = string.Empty;

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
}
