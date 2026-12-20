using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class TicketMessage
{
    [Key]
    public int TicketMessageId { get; set; }

    [Required]
    [MaxLength(4000)]
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Added (day 7b): "admin" for the support team, otherwise the requester's role.
    [MaxLength(20)]
    public string AuthorRole { get; set; } = "parent";

    public int TicketId { get; set; }
    [ForeignKey(nameof(TicketId))]
    public SupportTicket SupportTicket { get; set; } = null!;
    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}
