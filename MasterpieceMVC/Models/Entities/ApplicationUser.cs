using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace MasterpieceMVC.Models.Entities;

// ERD: USER
// Email, PasswordHash and PhoneNumber come from IdentityUser.
// Role is stored in Identity roles (AspNetRoles / AspNetUserRoles): Parent, Specialist, Admin.
public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "active";

    [MaxLength(5)]
    public string PreferredLanguage { get; set; } = "ar";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Added (day 3): extra answers from the parent pages (e.g. caregiver profile in Settings).
    public string? ProfileJson { get; set; }

    // Personal settings kept with the account (notification choices).
    public string? PreferencesJson { get; set; }

    public Specialist? Specialist { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.InverseProperty(nameof(Family.User))]
    public ICollection<Family> Families { get; set; } = new List<Family>();
    public ICollection<FamilyMember> FamilyMemberships { get; set; } = new List<FamilyMember>();
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
