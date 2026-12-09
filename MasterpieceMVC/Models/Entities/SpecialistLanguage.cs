using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

// ERD: SPECIALIST_LANGUAGE
public class SpecialistLanguage
{
    [Required]
    [MaxLength(10)]
    public string Language { get; set; } = string.Empty;

    public int SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist Specialist { get; set; } = null!;
}
