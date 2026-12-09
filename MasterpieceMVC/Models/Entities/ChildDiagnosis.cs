using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class ChildDiagnosis
{
    [Key]
    public int DiagnosisId { get; set; }

    [Required]
    [MaxLength(200)]
    public string DiagnosisName { get; set; } = string.Empty;
    public DateOnly? DiagnosedOn { get; set; }
    [MaxLength(1000)]
    public string? Note { get; set; }

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
}
