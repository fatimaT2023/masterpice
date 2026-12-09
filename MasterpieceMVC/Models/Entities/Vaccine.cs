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

    public ICollection<ChildVaccination> ChildVaccinations { get; set; } = new List<ChildVaccination>();
}
