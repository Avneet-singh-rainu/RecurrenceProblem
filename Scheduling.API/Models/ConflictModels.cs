namespace Scheduling.API.Models;

/// <summary>
/// Types of conflicts that can be detected during schedule validation.
/// </summary>
public enum ConflictType
{
    DistanceConstraint,
    CaregiverComplianceExpired,
    CaregiverNotPreferred,
    CaregiverNotAvailable,
    ScheduleOverlap,
    ExceedsDailyHourLimit,
    ExceedsWeeklyHourLimit,
    ClientAuthorizationExpired,
    ClientAuthorizationHoursExceeded
}

/// <summary>
/// Represents a detected conflict in the schedule.
/// </summary>
public class ConflictResult
{
    public ConflictType Type { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime? AffectedDate { get; set; }
    public string CaregiverName { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string Severity { get; set; } = "Medium"; // Low, Medium, High, Critical
}

/// <summary>
/// Pattern data used for conflict detection.
/// </summary>
public class PatternData
{
    public int PatternId { get; set; }
    public int ScheduleId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int CaregiverId { get; set; }
    public string CaregiverName { get; set; } = string.Empty;
    public string? ClientLocation { get; set; }
    public string RecurrenceRule { get; set; } = string.Empty;
    public string? ServiceType { get; set; }
}

/// <summary>
/// New schedule request for conflict detection.
/// </summary>
public class NewScheduleRequest
{
    public int ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public string ClientLocation { get; set; } = string.Empty;
    public List<PatternData> Patterns { get; set; } = new();
}

/// <summary>
/// Caregiver data including constraints, preferences, and availability.
/// </summary>
public class CaregiverData
{
    public int CaregiverId { get; set; }
    public string CaregiverName { get; set; } = string.Empty;
    public double MaxDailyHours { get; set; } = 16;
    public double MaxWeeklyHours { get; set; } = 60;
    public double? MaxDistanceMiles { get; set; }
    public DateTime? LicenseExpiry { get; set; }
    public DateTime? InsuranceExpiry { get; set; }
    public DateTime? CertificationExpiry { get; set; }
    public List<string> NotPreferredClients { get; set; } = new();
    public List<UnavailabilityPeriod> UnavailablePeriods { get; set; } = new();
}

/// <summary>
/// Represents a period when a caregiver is unavailable.
/// </summary>
public class UnavailabilityPeriod
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public TimeSpan? StartTime { get; set; }
    public TimeSpan? EndTime { get; set; }
    public string Reason { get; set; } = string.Empty;
}
