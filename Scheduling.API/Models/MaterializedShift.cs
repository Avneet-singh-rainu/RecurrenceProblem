namespace Scheduling.API.Models;

/// <summary>
/// Represents a single materialized shift occurrence with cumulative hours.
/// Used for conflict detection and shift scheduling.
/// </summary>
public class MaterializedShift
{
    public DateTime Date { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public double DurationHours { get; set; }
    
    // Cumulative hours tracking
    public double CumulativeDailyHours { get; set; }
    public double CumulativeWeeklyHours { get; set; }
    public DateTime WeekStartDate { get; set; }
    
    // References
    public int ScheduleId { get; set; }
    public int PatternId { get; set; }
    public int CaregiverId { get; set; }
    public string CaregiverName { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string? ClientLocation { get; set; }
    
    // Flags
    public bool IsNewSchedule { get; set; }
}
