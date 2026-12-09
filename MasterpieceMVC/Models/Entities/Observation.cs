using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Observation
{
    [Key]
    public int ObservationId { get; set; }

    // The id the page scripts use for this observation.
    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;
    // Extra details the pages keep with the record (who added it, age at the time ...).
    public string? DataJson { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    // Removed by the family (can be restored), not erased.
    public DateTime? DeletedAt { get; set; }


    [Required]
    [MaxLength(50)]
    public string ObservationType { get; set; } = string.Empty;
    [Required]
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
}
