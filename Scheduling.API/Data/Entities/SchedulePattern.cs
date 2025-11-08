namespace Scheduling.API.Data.Entities;

public class SchedulePattern
{
    public int PatternId { get; set; }
    public int ScheduleId { get; set; }
    public int CaregiverId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string? ServiceType { get; set; }
    public string RecurrenceRule { get; set; } = "1 1"; // Default: single occurrence
    public decimal? HourlyRate { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedAt { get; set; }

    // Navigation properties
    public virtual Schedule Schedule { get; set; } = null!;
    public virtual Caregiver Caregiver { get; set; } = null!;
}
