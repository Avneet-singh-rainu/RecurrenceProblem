namespace Scheduling.API.DTOs.Requests;

public class ConflictDetectionRequest
{
    internal UpdateSchedulePatternRequest request;

    public int? ScheduleId { get; set; } // Null for new schedules
    public int ClientId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public List<PatternForConflictCheck> Patterns { get; set; } = new();
    public int patternId { get; internal set; }
}

public class PatternForConflictCheck
{
    public int? PatternId { get; set; } // Null for new patterns
    public int CaregiverId { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string RecurrenceRule { get; set; } = "1 1";
}
