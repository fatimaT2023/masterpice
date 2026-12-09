using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class ChildMilestone
{
    [Key]
    public int ChildMilestoneId { get; set; }

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = string.Empty;
    public DateTime CheckedAt { get; set; } = DateTime.UtcNow;

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
    public int MilestoneId { get; set; }
    [ForeignKey(nameof(MilestoneId))]
    public Milestone Milestone { get; set; } = null!;
}
