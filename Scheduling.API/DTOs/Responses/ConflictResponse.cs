namespace Scheduling.API.DTOs.Responses;

public class ConflictDetectionResponse
{
    public List<ConflictDetail> AuthorizationConflict { get; set; } = new();
    public List<ConflictDetail> OverTimeConflict { get; set; } = new();
    public List<ConflictDetail> EmptyRateConflict { get; set; } = new();
    public List<ConflictDetail> OtherConflict { get; set; } = new();
    public List<ScheduleConflictDetail> ScheduleConflict { get; set; } = new();
    public List<object> Authorization { get; set; } = new();
    public List<object> OverTime { get; set; } = new();
    public List<object> ScheduleValidations { get; set; } = new();
    public int Status { get; set; } = 200;
    public string? Error { get; set; }
    public string? Message { get; set; }
    
    // Developer-friendly view: conflicts grouped by date
    public Dictionary<string, List<ConflictDetail>> ConflictsByDate { get; set; } = new();

    public bool HasConflicts => 
        AuthorizationConflict.Any() || 
        OverTimeConflict.Any() || 
        EmptyRateConflict.Any() || 
        OtherConflict.Any() ||
        ConflictsByDate.Any()||
        ScheduleConflict.Any();
}

public class ScheduleConflictDetail
{
    public string ConflictType { get; set; } = "Schedule";
    public string Description { get; set; } = string.Empty;
    public int Mode { get; set; } = 1;
    public DateTime? ConflictDate { get; set; }
    public TimeOnly? ConflictStartTime { get; set; }
    public TimeOnly? ConflictEndTime { get; set; }
    public TimeOnly? ExistingStartTime { get; set; }
    public TimeOnly? ExistingEndTime { get; set; }
    public int? CaregiverId { get; set; }
    public string? CaregiverName { get; set; }
    public int? ClientId { get; set; }
    public string? ClientName { get; set; }
    public int? ExistingClientId { get; set; }
    public string? ExistingClientName { get; set; }
}

public class ConflictDetail
{
    public string ConflictType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime? ConflictDate { get; set; }
    public int? CaregiverId { get; set; }
    public string? CaregiverName { get; set; }
    public int? ClientId { get; set; }
    public string? ClientName { get; set; }
    public string Severity { get; set; } = "Warning";
    public Dictionary<string, object> AdditionalInfo { get; set; } = new();
}

public enum ConflictTypeEnum
{
    CaregiverDoubleBooked,
    CaregiverMaxDailyHours,
    CaregiverMaxWeeklyHours,
    CaregiverUnavailable,
    ClientAuthorizationMissing,
    ClientAuthorizationExpired,
    ClientAuthorizationInsufficientHours,
    CaregiverNotPreferred,
    CaregiverComplianceIssue,
    ScheduleOverlap
}
