using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class SpecialistPost
{
    [Key]
    public int PostId { get; set; }

    [Required]
    [MaxLength(20)]
    public string PostType { get; set; } = string.Empty;
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;
    [MaxLength(1000)]
    public string? Caption { get; set; }
    [MaxLength(300)]
    public string? MediaUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int SpecialistId { get; set; }
    [ForeignKey(nameof(SpecialistId))]
    public Specialist Specialist { get; set; } = null!;
}
