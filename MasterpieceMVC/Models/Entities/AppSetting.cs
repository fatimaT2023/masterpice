using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.Entities;

// Platform settings the administrator can change (commission rate, admin settings page).
public class AppSetting
{
    [Key]
    [MaxLength(100)]
    public string SettingKey { get; set; } = string.Empty;

    public string? Value { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string? UpdatedByUserId { get; set; }
}
