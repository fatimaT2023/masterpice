using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Review
{
    [Key]
    public int ReviewId { get; set; }

    public int Rating { get; set; }
    [MaxLength(1000)]
    public string? Comment { get; set; }
    /// <summary>The parent chose to show their name beside it.</summary>
    public bool ShowName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Who wrote it (empty for reviews from before December 2026).</summary>
    public string? UserId { get; set; }
    [ForeignKey(nameof(UserId))]
    public ApplicationUser? User { get; set; }

    public int BookingId { get; set; }
    [ForeignKey(nameof(BookingId))]
    public Booking Booking { get; set; } = null!;
}
