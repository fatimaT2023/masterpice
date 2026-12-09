using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class ReportRecommendation
{
    [Key]
    public int RecommendationId { get; set; }

    public int OrderNo { get; set; }
    [Required]
    [MaxLength(1000)]
    public string Text { get; set; } = string.Empty;

    public int ReportId { get; set; }
    [ForeignKey(nameof(ReportId))]
    public Report Report { get; set; } = null!;

    public ICollection<FollowUpResponse> FollowUpResponses { get; set; } = new List<FollowUpResponse>();
}
