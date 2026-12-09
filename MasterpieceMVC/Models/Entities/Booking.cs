using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Booking
{
    [Key]
    public int BookingId { get; set; }

    // The id the page scripts use for this appointment ("RFQ-...").
    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;

    public DateOnly SessionDate { get; set; }
    public TimeOnly SessionTime { get; set; }
    [Required]
    [MaxLength(20)]
    public string ConsultationType { get; set; } = string.Empty;
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "pending";
    [MaxLength(1000)]
    public string? Reason { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal Price { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    // Written only by the server: history, proposed new time, cancel / decline details, meeting room name.
    public string? DataJson { get; set; }

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
    public int SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist Specialist { get; set; } = null!;

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public Review? Review { get; set; }
    public SessionNote? SessionNote { get; set; }
    public Report? Report { get; set; }
}
