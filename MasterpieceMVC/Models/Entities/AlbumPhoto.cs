using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class AlbumPhoto
{
    [Key]
    public int PhotoId { get; set; }

    [Required]
    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;
    [MaxLength(260)]
    public string? FileName { get; set; }
    [Required]
    [MaxLength(50)]
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    [MaxLength(450)]
    public string? UploadedByUserId { get; set; }
    [MaxLength(200)]
    public string? UploadedByName { get; set; }


    [Required]
    [MaxLength(300)]
    public string ImageUrl { get; set; } = string.Empty;
    [MaxLength(500)]
    public string? Caption { get; set; }
    public DateOnly? TakenOn { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
}
