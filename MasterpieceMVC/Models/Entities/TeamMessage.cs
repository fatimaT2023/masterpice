using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

/// <summary>One message between a specialist and the RAFIQ team. Each specialist has one conversation with the whole team.</summary>
public class TeamMessage
{
    [Key]
    public int TeamMessageId { get; set; }

    /// <summary>Made by the page, so a form sent twice is saved once.</summary>
    [Required, MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;
    [Required, MaxLength(2000)]
    public string Body { get; set; } = string.Empty;
    public bool FromTeam { get; set; }
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    /// <summary>When the other side opened it.</summary>
    public DateTime? ReadAt { get; set; }

    public int SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist Specialist { get; set; } = null!;
    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
    /// <summary>The monthly statement it talks about, if any.</summary>
    public int? PayoutStatementId { get; set; }
    [ForeignKey(nameof(PayoutStatementId))]
    public PayoutStatement? PayoutStatement { get; set; }
}
