using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Notification
{
    [Key]
    public int NotificationId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;
    [MaxLength(1000)]
    public string? Body { get; set; }
    [MaxLength(300)]
    public string? Link { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(64)]
    public string? ClientId { get; set; }
    [MaxLength(30)]
    public string? Type { get; set; }

    // A notice about a child reaches everyone who may open that child.
    public int? ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child? Child { get; set; }

    // Who has read it ({"<user id>": true}) and the extra fields the page uses.
    public string? DataJson { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}
