using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

/// <summary>One account's like, save or report. Each can be given once (unique index).</summary>
public class PostReaction
{
    [Key]
    public int ReactionId { get; set; }

    /// <summary>like, save (posts) or report (comments).</summary>
    [Required]
    [MaxLength(10)]
    public string Kind { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int PostId { get; set; }
    [ForeignKey(nameof(PostId))]
    public SpecialistPost Post { get; set; } = null!;

    /// <summary>Empty when it is about the post itself.</summary>
    public int? CommentId { get; set; }
    [ForeignKey(nameof(CommentId))]
    public PostComment? Comment { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}
