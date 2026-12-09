using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class FamilyMember
{
    [Key]
    public int FamilyMemberId { get; set; }

    [Required]
    [MaxLength(30)]
    public string Relationship { get; set; } = string.Empty;
    [Required]
    [MaxLength(30)]
    public string MemberRole { get; set; } = string.Empty;
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    public int FamilyId { get; set; }
    [ForeignKey(nameof(FamilyId))]
    public Family Family { get; set; } = null!;
    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}
