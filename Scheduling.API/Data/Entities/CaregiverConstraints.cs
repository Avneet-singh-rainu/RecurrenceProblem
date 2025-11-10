namespace Scheduling.API.Data.Entities;

public class CaregiverConstraints
{
    public int ConstraintId { get; set; }
    public int CaregiverId { get; set; }
    public int MaxDailyHours { get; set; } = 16;
    public int MaxWeeklyHours { get; set; } = 60;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedAt { get; set; }

    // Navigation property
    public virtual Caregiver Caregiver { get; set; } = null!;
    public int MaxDistanceMiles { get; set; } = 10;
}
