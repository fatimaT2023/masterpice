using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class SupportTicket
{
    [Key]
    public int TicketId { get; set; }

    [Required]
    [MaxLength(30)]
    public string Category { get; set; } = string.Empty;
    [Required]
    [MaxLength(150)]
    public string Subject { get; set; } = string.Empty;
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "new";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;

    // Added (day 7b): the page's ticket id, who asked (parent / specialist) and the contact name and e-mail they gave.
    [MaxLength(64)]
    public string? ClientId { get; set; }
    [MaxLength(20)]
    public string RequesterRole { get; set; } = "parent";
    [MaxLength(100)]
    public string? Name { get; set; }
    [MaxLength(254)]
    public string? Email { get; set; }

    public ICollection<TicketMessage> TicketMessages { get; set; } = new List<TicketMessage>();
}
