using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

// One payment request sent to JoPACC (CliQ). A Payment row is only created after JoPACC confirms it.
public class PaymentAttempt
{
    [Key]
    public int PaymentAttemptId { get; set; }

    [Required]
    [MaxLength(20)]
    public string Kind { get; set; } = string.Empty;          // subscription | session

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;

    public int? FamilyId { get; set; }
    [ForeignKey(nameof(FamilyId))]
    public Family? Family { get; set; }

    public int? BookingId { get; set; }
    [ForeignKey(nameof(BookingId))]
    public Booking? Booking { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }
    [Required]
    [MaxLength(3)]
    public string Currency { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? MessageId { get; set; }                   // JoPACC reference
    [MaxLength(100)]
    public string? InstructionId { get; set; }
    [Required]
    [MaxLength(64)]
    public string EndToEnd { get; set; } = string.Empty;     // our own id, sent to JoPACC

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = string.Empty;       // initiated | completed | rejected | failed

    public int? PaymentId { get; set; }
    [ForeignKey(nameof(PaymentId))]
    public Payment? Payment { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
