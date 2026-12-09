using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class FollowUpResponse
{
    [Key]
    public int ResponseId { get; set; }

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = string.Empty;

    public int FollowUpId { get; set; }
    [ForeignKey(nameof(FollowUpId))]
    public ReportFollowUp ReportFollowUp { get; set; } = null!;
    public int RecommendationId { get; set; }
    [ForeignKey(nameof(RecommendationId))]
    public ReportRecommendation ReportRecommendation { get; set; } = null!;
}
