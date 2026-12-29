using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

/// <summary>Something a specialist shares with every family on their profile: a tip, an activity, an answer or a video.</summary>
public class SpecialistPost
{
    [Key]
    public int PostId { get; set; }

    /// <summary>The id used in addresses.</summary>
    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;

    /// <summary>tip, activity, question or video.</summary>
    [Required]
    [MaxLength(20)]
    public string PostType { get; set; } = string.Empty;
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;
    [MaxLength(1000)]
    public string? Caption { get; set; }
    /// <summary>The name of the picture's file in App_Data/posts.</summary>
    [MaxLength(300)]
    public string? MediaUrl { get; set; }
    /// <summary>A public video link (https).</summary>
    [MaxLength(500)]
    public string? VideoUrl { get; set; }
    /// <summary>The colour and the baby on the cover (SpecialistLookService). Empty: chosen by the site.</summary>
    [MaxLength(20)]
    public string? Colour { get; set; }
    [MaxLength(20)]
    public string? Figure { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Set when an administrator took the post off the profile. Only the specialist still sees it, with the reason.</summary>
    public DateTime? HiddenAt { get; set; }
    [MaxLength(500)]
    public string? HiddenReason { get; set; }

    public int SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist Specialist { get; set; } = null!;
}
