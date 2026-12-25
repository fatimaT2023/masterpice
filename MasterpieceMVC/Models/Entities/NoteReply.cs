using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

// What Rafiq answered to a note in the growth journal (NoteAdviceService). One reply per note and language.
public class NoteReply
{
    [Key]
    public int NoteReplyId { get; set; }

    [Required]
    [MaxLength(5)]
    public string Language { get; set; } = "ar";

    // A short answer that shows the note was understood.
    [MaxLength(500)]
    public string Reply { get; set; } = string.Empty;
    // What repeats across the family's recent notes; empty when nothing does.
    [MaxLength(500)]
    public string? Pattern { get; set; }
    // What to try at home, one step on each line.
    [Required]
    [MaxLength(1500)]
    public string Steps { get; set; } = string.Empty;
    public bool SuggestSpecialist { get; set; }
    [MaxLength(100)]
    public string? Model { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int ObservationId { get; set; }
    [ForeignKey(nameof(ObservationId))]
    public Observation Observation { get; set; } = null!;

    // An idea from the activity library that fits the note and the child's age.
    public int? ActivityId { get; set; }
    [ForeignKey(nameof(ActivityId))]
    public Activity? Activity { get; set; }
}
