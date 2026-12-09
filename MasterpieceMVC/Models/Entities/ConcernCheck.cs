using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MasterpieceMVC.Models.Entities;

public class ConcernCheck
{
    [Key]
    public int ConcernCheckId { get; set; }

    [Required]
    [MaxLength(100)]
    public string Topic { get; set; } = string.Empty;
    public string? WhatNoticed { get; set; }
    [MaxLength(50)]
    public string? Onset { get; set; }
    [MaxLength(500)]
    public string? Context { get; set; }
    public bool ReportedLoss { get; set; }
    [Required]
    [MaxLength(20)]
    public string ResultLevel { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Added (day 3): the full answers of the concern check, as the page saves them.
    public string? AnswersJson { get; set; }

    public int ChildId { get; set; }
    [ForeignKey(nameof(ChildId))]
    public Child Child { get; set; } = null!;
    public int? SupportAreaId { get; set; }
    [ForeignKey(nameof(SupportAreaId))]
    public SupportArea? SupportArea { get; set; }
}
