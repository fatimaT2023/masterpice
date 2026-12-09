using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class ChildActivity
{
    [Key]
    public int ChildActivityId { get; set; }

    // The observation the family saved for this activity (same id).
    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;


    public DateOnly ActivityDate { get; set; }
    [Required]
    [MaxLength(30)]
    public string Outcome { get; set; } = string.Empty;
    [MaxLength(500)]
    public string? Note { get; set; }

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
    public int ActivityId { get; set; }
    [ForeignKey(nameof(ActivityId))]
    public Activity Activity { get; set; } = null!;
}
