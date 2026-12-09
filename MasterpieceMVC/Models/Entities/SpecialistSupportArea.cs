using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

// ERD: COVERS
public class SpecialistSupportArea
{

    public int SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist Specialist { get; set; } = null!;
    public int SupportAreaId { get; set; }
    [ForeignKey(nameof(SupportAreaId))]
    public SupportArea SupportArea { get; set; } = null!;
}
