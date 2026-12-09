using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class SpecialistCredential
{
    [Key]
    public int CredentialId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;
    [Required]
    [MaxLength(200)]
    public string Issuer { get; set; } = string.Empty;
    public int YearObtained { get; set; }

    public int SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist Specialist { get; set; } = null!;
}
