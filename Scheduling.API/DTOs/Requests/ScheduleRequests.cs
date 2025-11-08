namespace Scheduling.API.DTOs.Requests;

public class CreateScheduleRequest
{
    public int ClientId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string RecurrenceRule { get; set; } = "1 1"; // Default: single occurrence
    public List<CreateSchedulePatternRequest> Patterns { get; set; } = new();
    public bool IgnoreConflicts { get; set; } = false; // Set to true to bypass conflict validation
}

public class CreateSchedulePatternRequest
{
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
}

public class UpdateScheduleRequest
{
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public UpdateScope Scope { get; set; } = UpdateScope.AllOccurrences;
    public DateTime? OccurrenceDate { get; set; } // Required for ThisOnly and ThisAndForward
}

public class UpdateSchedulePatternRequest
{
    public int? CaregiverId { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string? ServiceType { get; set; }
    public string? RecurrenceRule { get; set; }
    public decimal? HourlyRate { get; set; }
    public bool? IsActive { get; set; }
    public string? Notes { get; set; }
    public UpdateScope Scope { get; set; } = UpdateScope.AllOccurrences;
    public DateTime? OccurrenceDate { get; set; } // Required for ThisOnly and ThisAndForward
}

public enum UpdateScope
{
    ThisOnly = 1,
    ThisAndForward = 2,
    AllOccurrences = 3
}
