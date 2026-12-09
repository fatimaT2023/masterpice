using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Subscription
{
    [Key]
    public int SubscriptionId { get; set; }

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    // Added (day 3): renewal switched off; benefits stay until EndDate.
    public bool CancelAtPeriodEnd { get; set; }

    public int PlanId { get; set; }
    [ForeignKey(nameof(PlanId))]
    public Plan Plan { get; set; } = null!;
    public int FamilyId { get; set; }
    [ForeignKey(nameof(FamilyId))]
    public Family Family { get; set; } = null!;

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
