using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

// One payment request sent to JoPACC (CliQ) or PayPal. A Payment row is only created after they confirm it.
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

    [Required]
    [MaxLength(30)]
    public string Method { get; set; } = "cliq";             // cliq | paypal
    // What PayPal was asked for: it has no dinar, so the price above is charged in dollars.
    [Column(TypeName = "decimal(10,2)")]
    public decimal? ChargedAmount { get; set; }
    [MaxLength(3)]
    public string? ChargedCurrency { get; set; }

    [MaxLength(100)]
    public string? MessageId { get; set; }                   // JoPACC reference, or the PayPal order
    [MaxLength(100)]
    public string? InstructionId { get; set; }               // for PayPal: the payment it took
    [Required]
    [MaxLength(64)]
    public string EndToEnd { get; set; } = string.Empty;     // our own id, sent with the request

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = string.Empty;       // initiated | completed | rejected | failed | cancelled | refunded

    public int? PaymentId { get; set; }
    [ForeignKey(nameof(PaymentId))]
    public Payment? Payment { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
