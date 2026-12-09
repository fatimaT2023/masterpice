using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class ChildVaccination
{
    [Key]
    public int ChildVaccinationId { get; set; }

    // The id the page scripts use for this dose.
    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;
    // Extra details the pages keep with the record (who added it, age at the time ...).
    public string? DataJson { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    // Removed by the family (can be restored), not erased.
    public DateTime? DeletedAt { get; set; }

    // Name as written on the vaccination card (doses outside the national schedule have no VaccineId).
    [Required]
    [MaxLength(200)]
    public string VaccineName { get; set; } = string.Empty;


    public DateOnly DateGiven { get; set; }
    [MaxLength(200)]
    public string? Provider { get; set; }
    [MaxLength(500)]
    public string? Note { get; set; }

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
    public int? VaccineId { get; set; }
    [ForeignKey(nameof(VaccineId))]
    public Vaccine? Vaccine { get; set; }
}
