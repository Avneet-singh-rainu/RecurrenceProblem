namespace Scheduling.API.Data.Entities;

public class CaregiverAvailability
{
    public int AvailabilityId { get; set; }
    public int CaregiverId { get; set; }
    public int DayOfWeek { get; set; } // 0=Sunday, 1=Monday, ..., 6=Saturday
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public bool IsAvailable { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public virtual Caregiver Caregiver { get; set; } = null!;
}
