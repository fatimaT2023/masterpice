using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Specialist
{
    [Key]
    public int SpecialistId { get; set; }

    // Added: id used by the pages, the rest of the profile document, the review record and dates.
    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;
    public string? ProfileJson { get; set; }
    public string? ReviewJson { get; set; }
    /// <summary>How the profile looks: colour, cover, order (Services/SpecialistLookService.cs).</summary>
    [MaxLength(1000)]
    public string? LookJson { get; set; }
    /// <summary>Where the monthly transfer goes.</summary>
    [MaxLength(127)]
    public string? PayPalEmail { get; set; }
    /// <summary>When the specialist last opened the comments under their posts.</summary>
    public DateTime? PostsSeenAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string? Bio { get; set; }
    public int ExperienceYears { get; set; }
    [MaxLength(200)]
    public string? Qualification { get; set; }
    [MaxLength(100)]
    public string? LicenseNumber { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal SessionFee { get; set; }
    [Required]
    [MaxLength(3)]
    public string Currency { get; set; } = string.Empty;
    public bool OffersOnline { get; set; }
    public bool OffersInPerson { get; set; }
    [Required]
    [MaxLength(20)]
    public string VerificationStatus { get; set; } = "pending";
    [MaxLength(260)]
    public string? CredentialFileName { get; set; }
    public DateTime? ApprovedAt { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
    public int SpecialtyId { get; set; }
    [ForeignKey(nameof(SpecialtyId))]
    public Specialty Specialty { get; set; } = null!;

    public ICollection<AdminAction> AdminActions { get; set; } = new List<AdminAction>();
    public ICollection<Conversation> Conversations { get; set; } = new List<Conversation>();
    public ICollection<CareConnection> CareConnections { get; set; } = new List<CareConnection>();
    public ICollection<SpecialistCredential> SpecialistCredentials { get; set; } = new List<SpecialistCredential>();
    public ICollection<SpecialistPost> SpecialistPosts { get; set; } = new List<SpecialistPost>();
    public ICollection<SpecialistAvailability> SpecialistAvailabilities { get; set; } = new List<SpecialistAvailability>();
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    public ICollection<SpecialistSupportArea> SpecialistSupportAreas { get; set; } = new List<SpecialistSupportArea>();
    public ICollection<SpecialistLanguage> SpecialistLanguages { get; set; } = new List<SpecialistLanguage>();
}
