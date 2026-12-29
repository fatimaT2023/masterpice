using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Plan
{
    [Key]
    public int PlanId { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    [Column(TypeName = "decimal(10,2)")]
    /// <summary>In US dollars. CliQ takes the same amount in dinars (PayPalService.ToDinars).</summary>
    public decimal MonthlyPrice { get; set; }
    public int MaxChildren { get; set; }
    public int DailyActivities { get; set; }

    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
}
