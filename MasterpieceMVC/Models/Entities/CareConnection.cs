using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class CareConnection
{
    [Key]
    public int ConnectionId { get; set; }

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = string.Empty;
    public bool ShareObservations { get; set; }
    public bool ShareActivities { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Request details the page shows (request id, sharing dates, activity guidance, earlier records ...).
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
}
