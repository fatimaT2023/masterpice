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

    public ICollection<TicketMessage> TicketMessages { get; set; } = new List<TicketMessage>();
}
