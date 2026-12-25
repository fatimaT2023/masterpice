using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Activity
{
    [Key]
    public int ActivityId { get; set; }

    // The id of the idea in the activity library (daily-moments.js).
    [Required]
    [MaxLength(80)]
    public string ActivityKey { get; set; } = string.Empty;


    [Required]
    [MaxLength(200)]
    public string TitleAr { get; set; } = string.Empty;
    [Required]
    [MaxLength(200)]
    public string TitleEn { get; set; } = string.Empty;
    public int MinAgeMonths { get; set; }
    public int MaxAgeMonths { get; set; }
    [MaxLength(500)]
    public string? Goal { get; set; }

    /// <summary>Not offered to families now (Content page of the admin). Days already saved with it stay.</summary>
    public bool IsPaused { get; set; }
    public ICollection<ChildActivity> ChildActivities { get; set; } = new List<ChildActivity>();
}
