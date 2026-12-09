using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Conversation
{
    [Key]
    public int ConversationId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Id the page scripts use for the thread.
    [MaxLength(64)]
    public string? ClientId { get; set; }

    // Read markers per viewer ("parent:<id>" / "specialist:<id>") and the shared-entry reviews.
    public string? DataJson { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
    public int SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist Specialist { get; set; } = null!;
    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;

    public ICollection<Message> Messages { get; set; } = new List<Message>();
}
