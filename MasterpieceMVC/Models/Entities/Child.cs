using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class Child
{
    [Key]
    public int ChildId { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    [Required]
    [MaxLength(10)]
    public string Gender { get; set; } = string.Empty;
    public bool BornEarly { get; set; }
    public DateOnly? ExpectedDueDate { get; set; }
    [MaxLength(500)]
    public string? SupportSituation { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Added (day 3): id used by the page scripts (e.g. "child_5f2..."), unique.
    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;

    // Added (day 3): extra profile document from the parent pages (About me, avatar, background history,
    // support journey, support profile, screening progress). Core fields stay in their own columns.
    public string? ProfileJson { get; set; }

    // Added (day 3): archived profiles are kept but hidden and not counted in the plan limit.
    public DateTime? ArchivedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Added (day 7b): the caregiver responsible for this child (null = the family owner), set by an administrator,
    // and a hold when that person's account was deactivated and nobody took over yet.
    [MaxLength(450)]
    public string? PrimaryManagerId { get; set; }
    [ForeignKey(nameof(PrimaryManagerId))]
    public ApplicationUser? PrimaryManager { get; set; }
    public bool ResponsibilityHold { get; set; }

    public int FamilyId { get; set; }
    [ForeignKey(nameof(FamilyId))]
    public Family Family { get; set; } = null!;

    public ICollection<AiChatMessage> AiChatMessages { get; set; } = new List<AiChatMessage>();
    public ICollection<Conversation> Conversations { get; set; } = new List<Conversation>();
    public ICollection<CareConnection> CareConnections { get; set; } = new List<CareConnection>();
    public ICollection<ConcernCheck> ConcernChecks { get; set; } = new List<ConcernCheck>();
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    public ICollection<ChildDiagnosis> ChildDiagnoses { get; set; } = new List<ChildDiagnosis>();
    public ICollection<Observation> Observations { get; set; } = new List<Observation>();
    public ICollection<ChildVaccination> ChildVaccinations { get; set; } = new List<ChildVaccination>();
    public ICollection<GrowthMeasurement> GrowthMeasurements { get; set; } = new List<GrowthMeasurement>();
    public ICollection<HealthNote> HealthNotes { get; set; } = new List<HealthNote>();
    public ICollection<ChildMilestone> ChildMilestones { get; set; } = new List<ChildMilestone>();
    public ICollection<ChildActivity> ChildActivities { get; set; } = new List<ChildActivity>();
    public ICollection<AlbumPhoto> AlbumPhotos { get; set; } = new List<AlbumPhoto>();
    public ICollection<ChildSupportArea> ChildSupportAreas { get; set; } = new List<ChildSupportArea>();
}
