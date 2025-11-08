namespace Scheduling.API.DTOs.Responses;

public class ScheduleResponse
{
    public int ScheduleId { get; set; }
    public int ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string RecurrenceRule { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public List<SchedulePatternResponse> Patterns { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

public class SchedulePatternResponse
{
    public int PatternId { get; set; }
    public int ScheduleId { get; set; }
    public int CaregiverId { get; set; }
    public string CaregiverName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string? ServiceType { get; set; }
    public decimal HoursPerOccurrence { get; set; }
    public string RecurrenceRule { get; set; } = string.Empty;
    public string RecurrenceDescription { get; set; } = string.Empty;
    public decimal? HourlyRate { get; set; }
    public bool IsActive { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

public class MaterializedScheduleResponse
{
    public int ScheduleId { get; set; }
    public int ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public List<ScheduleOccurrenceResponse> Occurrences { get; set; } = new();
}

public class ScheduleOccurrenceResponse
{
    public DateTime OccurrenceDate { get; set; }
    public int PatternId { get; set; }
    public int CaregiverId { get; set; }
    public string CaregiverName { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public decimal Hours { get; set; }
    public string? Notes { get; set; }
}
