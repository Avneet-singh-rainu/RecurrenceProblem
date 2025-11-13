using System;
using System.Collections.Generic;

namespace RecurrenceProblemSolution.Models
{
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
        public string RecurrenceRule { get; set; } = string.Empty;
        public string? ServiceType { get; set; }
        public string ClientLocation { get; set; } = string.Empty; // "latitude,longitude" format

    }

    public class CaregiverData
    {
        public int CaregiverId { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
        public string HomeLocation { get; set; } = string.Empty;
        public DateTime? LicenseExpiry { get; set; }
        public DateTime? InsuranceExpiry { get; set; }
        public DateTime? CertificationExpiry { get; set; }
        public List<string> NotPreferredClients { get; set; } = new();
        public List<UnavailabilityPeriod> UnavailablePeriods { get; set; } = new();
        public int MaxDailyHours { get; set; } = 16;
        public int MaxWeeklyHours { get; set; } = 60;
        public double? MaxDistanceMiles { get; set; }
    }

    public class MaterializedShift
    {
        public int ScheduleId { get; set; }
        public int PatternId { get; set; }
        public DateTime Date { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public int CaregiverId { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
        public string ClientName { get; set; } = string.Empty;
        public double DurationHours { get; set; }
        public DateTime WeekStartDate { get; set; }
        public double CumulativeDailyHours { get; set; }
        public double CumulativeWeeklyHours { get; set; }
        public bool IsNewSchedule { get; set; } // True if this is from the new schedule being inserted
        public string ClientLocation { get; set; } = string.Empty; // Location for distance calculation
        public string? ServiceType { get; set; }
        public DateTime GetFullStartDateTime() => Date.Add(StartTime);
        public DateTime GetFullEndDateTime() => Date.Add(EndTime);
    }

    public enum ConflictType
    {
        ScheduleOverlap,
        CaregiverComplianceExpired,
        CaregiverNotPreferred,
        CaregiverNotAvailable,
        ExceedsWeeklyHourLimit,
        ExceedsDailyHourLimit,
        AuthorizationLimitExceeded,
        AdHocAuthorizationLimitExceeded,
        AdHocWeeklyLimitExceeded,
        DistanceConstraint
    }

    public class ConflictResult
    {
        public ConflictType Type { get; set; }
        public string Description { get; set; } = string.Empty;
        public DateTime? AffectedDate { get; set; }
        public string? CaregiverName { get; set; }
        public string? ClientName { get; set; }
        public string Severity { get; set; } = "Medium";
    }
    public class PatternUsageSummary
    {
        public int PatternId { get; set; } = 0;
        public double TotalHours { get; set; } = 0;
        public int TotalVisits { get; set; } = 0;
        public string? ServiceType { get; set; }
    }
}