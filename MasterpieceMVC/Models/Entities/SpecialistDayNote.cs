using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

/// <summary>A sticky note a specialist pinned on a day of the calendar. Only the specialist sees it.</summary>
public class SpecialistDayNote
{
    [Key]
    public int NoteId { get; set; }

    public DateOnly Day { get; set; }
    [Required]
    [MaxLength(90)]
    public string Text { get; set; } = string.Empty;
    [Required]
    [MaxLength(10)]
    public string Colour { get; set; } = "lemon";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public int SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist Specialist { get; set; } = null!;
}
