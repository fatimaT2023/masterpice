using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Specialty
{
    [Key]
    public int SpecialtyId { get; set; }

    // Added: the key the pages use (speech, psychology ...).
    [Required]
    [MaxLength(30)]
    public string SpecialtyKey { get; set; } = string.Empty;
    [Required]
    [MaxLength(100)]
    public string NameAr { get; set; } = string.Empty;
    [Required]
    [MaxLength(100)]
    public string NameEn { get; set; } = string.Empty;

    public ICollection<Specialist> Specialists { get; set; } = new List<Specialist>();
}
