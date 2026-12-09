using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

// ERD: NEEDS SUPPORT IN
public class ChildSupportArea
{

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
    public int SupportAreaId { get; set; }
    [ForeignKey(nameof(SupportAreaId))]
    public SupportArea SupportArea { get; set; } = null!;
}
