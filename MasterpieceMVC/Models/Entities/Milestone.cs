using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Milestone
{
    [Key]
    public int MilestoneId { get; set; }

    // "cdc<age>:<area>:<index>", the key the Milestones page uses.
    [Required]
    [MaxLength(50)]
    public string MilestoneKey { get; set; } = string.Empty;


    public int AgeMonths { get; set; }
    [Required]
    [MaxLength(50)]
    public string Area { get; set; } = string.Empty;
    [Required]
    [MaxLength(500)]
    public string TextAr { get; set; } = string.Empty;
    [Required]
    [MaxLength(500)]
    public string TextEn { get; set; } = string.Empty;

    /// <summary>Turned off on the Content page of the admin. Families do not see it; what they ticked stays.</summary>
    public bool IsHidden { get; set; }
    public ICollection<ChildMilestone> ChildMilestones { get; set; } = new List<ChildMilestone>();
}
