using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Entities;

/// <summary>
/// Represents an individual guest belonging to a <see cref="GuestGroup"/>.
/// </summary>
public class Guest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GuestGroupId { get; set; }
    public string FullName { get; set; } = "";
    public AgeGroup AgeGroup { get; set; } = AgeGroup.Adult;
    public AttendanceStatus AttendanceStatus { get; set; } = AttendanceStatus.Pending;
    public ResponseSource? ResponseSource { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public string? DietaryNotes { get; set; }
    public bool IsPlusOne { get; set; }
    public int DisplayOrder { get; set; }
    public DateTime? RespondedAt { get; set; }

    public GuestGroup? GuestGroup { get; set; }
    public User? UpdatedByUser { get; set; }
}
