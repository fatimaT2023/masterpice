using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Report
{
    [Key]
    public int ReportId { get; set; }

    // Areas discussed, home activities, next steps and the note to the family.
    public string? DataJson { get; set; }


    [Required]
    public string Summary { get; set; } = string.Empty;
    public string? Observations { get; set; }
    public string? FollowUpPlan { get; set; }
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "draft";
    public DateTime? SubmittedAt { get; set; }

    public int BookingId { get; set; }
    [ForeignKey(nameof(BookingId))]
    public Booking Booking { get; set; } = null!;

    public ICollection<ReportFollowUp> ReportFollowUps { get; set; } = new List<ReportFollowUp>();
    public ICollection<ReportRecommendation> ReportRecommendations { get; set; } = new List<ReportRecommendation>();
}
