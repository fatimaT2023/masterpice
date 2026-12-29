using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

/// <summary>One specialist's month: the finished sessions whose money is sent together, in one transfer.</summary>
public class PayoutStatement
{
    [Key]
    public int PayoutStatementId { get; set; }

    /// <summary>Part of the number PayPal gets, so one transfer is never made twice.</summary>
    [Required, MaxLength(40)]
    public string ClientId { get; set; } = string.Empty;
    /// <summary>The first day of the month.</summary>
    public DateOnly Month { get; set; }
    /// <summary>The specialist's part of the sessions, in dinars.</summary>
    [Column(TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>What the specialist said: approved, question, or nothing yet.</summary>
    [MaxLength(20)]
    public string? Answer { get; set; }
    public DateTime? AnsweredAt { get; set; }

    /// <summary>ready, sending (PayPal has it, or its answer was lost), paid or failed.</summary>
    [Required, MaxLength(20)]
    public string Status { get; set; } = "ready";
    /// <summary>paypal, or outside when the administrator sent it another way.</summary>
    [MaxLength(20)]
    public string? Method { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal? Dollars { get; set; }
    [MaxLength(127)]
    public string? SentTo { get; set; }
    /// <summary>A new number for each new try after a refusal.</summary>
    public int Attempt { get; set; }
    [MaxLength(60)]
    public string? BatchId { get; set; }
    /// <summary>What PayPal last said: a state while it is on its way, a reason after a refusal.</summary>
    [MaxLength(80)]
    public string? Detail { get; set; }
    [MaxLength(100)]
    public string? Reference { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime? PaidAt { get; set; }

    public int SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist Specialist { get; set; } = null!;
    /// <summary>The administrator who sent it.</summary>
    public string? UserId { get; set; }
    [ForeignKey(nameof(UserId))]
    public ApplicationUser? User { get; set; }

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
