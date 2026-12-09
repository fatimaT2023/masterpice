using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class SupportArea
{
    [Key]
    public int SupportAreaId { get; set; }

    [Required]
    [MaxLength(50)]
    public string AreaKey { get; set; } = string.Empty;
    [Required]
    [MaxLength(100)]
    public string NameAr { get; set; } = string.Empty;
    [Required]
    [MaxLength(100)]
    public string NameEn { get; set; } = string.Empty;

    public ICollection<ConcernCheck> ConcernChecks { get; set; } = new List<ConcernCheck>();
    public ICollection<SpecialistSupportArea> SpecialistSupportAreas { get; set; } = new List<SpecialistSupportArea>();
    public ICollection<ChildSupportArea> ChildSupportAreas { get; set; } = new List<ChildSupportArea>();
}
