using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class GrowthMeasurement
{
    [Key]
    public int MeasurementId { get; set; }

    // The id the page scripts use for this measurement.
    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;
    // Extra details the pages keep with the record (who added it, age at the time ...).
    public string? DataJson { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    // Removed by the family (can be restored), not erased.
    public DateTime? DeletedAt { get; set; }


    public DateOnly MeasuredOn { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal? WeightKg { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal? HeightCm { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal? HeadCircumferenceCm { get; set; }

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
}
