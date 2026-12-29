using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Vaccine
{
    [Key]
    public int VaccineId { get; set; }

    [Required]
    [MaxLength(50)]
    public string ScheduleKey { get; set; } = string.Empty;
    [Required]
    [MaxLength(100)]
    public string NameAr { get; set; } = string.Empty;
    [Required]
    [MaxLength(100)]
    public string NameEn { get; set; } = string.Empty;
    public int DueAgeMonths { get; set; }
    public int DoseNumber { get; set; }
    /// <summary>What it protects from. Null: not filled yet by the seeder.</summary>
    [MaxLength(200)]
    public string? NoteEn { get; set; }
    [MaxLength(200)]
    public string? NoteAr { get; set; }
    /// <summary>Only for children born on this day or later.</summary>
    public DateOnly? BornFrom { get; set; }
    /// <summary>Turned off on the Content page of the admin. Doses families recorded stay.</summary>
    public bool IsHidden { get; set; }

    public ICollection<ChildVaccination> ChildVaccinations { get; set; } = new List<ChildVaccination>();
}
