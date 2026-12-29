using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Payment
{
    [Key]
    public int PaymentId { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }
    [Required]
    [MaxLength(3)]
    public string Currency { get; set; } = string.Empty;
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = string.Empty;
    [Column(TypeName = "decimal(5,4)")]
    public decimal CommissionRate { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal Commission { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal SpecialistNet { get; set; }
    [MaxLength(20)]
    public string? PayoutStatus { get; set; }
    public DateTime? PaidAt { get; set; }
    [MaxLength(100)]
    public string? Reference { get; set; }
    [MaxLength(30)]
    public string? Method { get; set; }                      // cliq (JoPACC) or paypal; null = older demo payment
    public DateTime? TransferredAt { get; set; }
    public DateTime? RefundedAt { get; set; }
    /// <summary>The monthly statement this session's money is sent with.</summary>
    public int? PayoutStatementId { get; set; }
    [ForeignKey(nameof(PayoutStatementId))]
    public PayoutStatement? PayoutStatement { get; set; }

    public int? BookingId { get; set; }
    [ForeignKey(nameof(BookingId))]
    public Booking? Booking { get; set; }
    public int? SubscriptionId { get; set; }
    [ForeignKey(nameof(SubscriptionId))]
    public Subscription? Subscription { get; set; }
    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}
