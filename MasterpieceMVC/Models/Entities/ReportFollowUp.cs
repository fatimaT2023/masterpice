using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class ReportFollowUp
{
    [Key]
    public int FollowUpId { get; set; }

    [MaxLength(2000)]
    public string? Note { get; set; }
    public DateOnly? ReminderDate { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public int ReportId { get; set; }
    [ForeignKey(nameof(ReportId))]
    public Report Report { get; set; } = null!;

    public ICollection<FollowUpResponse> FollowUpResponses { get; set; } = new List<FollowUpResponse>();
}
