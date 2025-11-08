namespace Scheduling.API.Data.Entities;

public class Schedule
{
    public int ScheduleId { get; set; }
    public int ClientId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string RecurrenceRule { get; set; } = "1 1"; // Matches PostgreSQL: default single occurrence
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedAt { get; set; }

    // Navigation properties
    public virtual Client Client { get; set; } = null!;
    public virtual ICollection<SchedulePattern> Patterns { get; set; } = new List<SchedulePattern>();
}
