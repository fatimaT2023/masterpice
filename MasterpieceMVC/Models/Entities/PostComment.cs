using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

/// <summary>What a parent (or the specialist) wrote under a post, or an answer to it.</summary>
public class PostComment
{
    [Key]
    public int CommentId { get; set; }

    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;

    /// <summary>Empty when the writer deleted it but others had already answered.</summary>
    [MaxLength(500)]
    public string Body { get; set; } = string.Empty;

    /// <summary>The writer chose to show their name. Otherwise families read "Family of a 3-year-old".</summary>
    public bool ShowName { get; set; }

    /// <summary>Only used to say the child's age beside the comment.</summary>
    public DateOnly? ChildBorn { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? HiddenAt { get; set; }
    /// <summary>Written by the administrator who hid it. Only the writer reads it.</summary>
    [MaxLength(500)]
    public string? HiddenReason { get; set; }

    public int PostId { get; set; }
    [ForeignKey(nameof(PostId))]
    public SpecialistPost Post { get; set; } = null!;

    /// <summary>The comment this one answers. Answers are one level deep.</summary>
    public int? ParentId { get; set; }
    [ForeignKey(nameof(ParentId))]
    public PostComment? Parent { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}
