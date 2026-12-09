using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class SessionNote
{
    [Key]
    public int SessionNoteId { get; set; }

    public string? Notes { get; set; }
    public string? Observations { get; set; }
    public string? NextSteps { get; set; }
    public DateTime? CompletedAt { get; set; }

    public int BookingId { get; set; }
    [ForeignKey(nameof(BookingId))]
    public Booking Booking { get; set; } = null!;
}
