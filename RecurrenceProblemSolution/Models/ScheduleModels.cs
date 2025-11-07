using System;
using System.Collections.Generic;

namespace RecurrenceProblemSolution.Models
{
    public class UpdateRequest
    {
        public int ScheduleId { get; set; }
        public DateTime OccurrenceDate { get; set; }
        public int UpdateType { get; set; }
        public TimeSpan? NewStartTime { get; set; }
        public TimeSpan? NewEndTime { get; set; }
        public string? NewCaregiverName { get; set; }
        public string? NewServiceType { get; set; }
        public string? NewRecurrenceRule { get; set; }
        public DateTime? EffectiveDate { get; set; }
    }

    public class ScheduleInfo
    {
        public int ScheduleId { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
        public string ClientName { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string RecurrenceRule { get; set; } = string.Empty;
        public string? ServiceType { get; set; }
    }

    public class CaregiverConstraints
    {
        public string CaregiverName { get; set; } = string.Empty;
        public int MaxDailyHours { get; set; } = 16;
        public int MaxWeeklyHours { get; set; } = 60;
        public DateTime? LicenseExpiry { get; set; }
        public DateTime? InsuranceExpiry { get; set; }
        public DateTime? CertificationExpiry { get; set; }
        public List<UnavailabilityPeriod> UnavailablePeriods { get; set; } = new();
        public List<string> NotPreferredClients { get; set; } = new();
    }
    public class SchedulePatternInfo
    {
        public int PatternId { get; set; }
        public int ScheduleId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string RecurrenceRule { get; set; } = string.Empty;
        public string? ServiceType { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
    }

    // Pattern-specific information (used in UpdateService)
    public class PatternInfo
    {
        public int PatternId { get; set; }
        public int ScheduleId { get; set; }
        public string ClientName { get; set; } = string.Empty;
        public string CaregiverName { get; set; } = string.Empty;
        public int CaregiverId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string RecurrenceRule { get; set; } = string.Empty;
        public string? ServiceType { get; set; }
    }

    public class UnavailabilityPeriod
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan? StartTime { get; set; }
        public TimeSpan? EndTime { get; set; }
        public string Reason { get; set; } = string.Empty;
    }
}