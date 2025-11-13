using System;
using System.Collections.Generic;

namespace RecurrenceProblemSolution.Models
{
    public class ClientAuthorization
    {
        public string ClientName { get; set; } = string.Empty;
        public int MaxWeeklyHours { get; set; }
        public int MaxDailyHours { get; set; }
        public DateTime AuthorizationStart { get; set; }
        public DateTime AuthorizationEnd { get; set; }
        public int TotalAuthorizedHours { get; set; }
        public int AuthorizationId { get; set; }
        public int ClientId { get; set; }
        public string ServiceType { get; set; } = string.Empty;
        public string LimitType { get; set; } = string.Empty;   // "Hours" | "Visits"
        public string LimitUnit { get; set; } = string.Empty;   // "Day" | "Week" | "Month" | "Year" | "Authorization"
        public double LimitValue { get; set; }
        public DateTime AuthStart { get; set; }
        public DateTime AuthEnd { get; set; }
        public bool IsActive { get; set; }
    }

    public class ScheduleOccurrence
    {
        public int ScheduleId { get; set; }
        public string? ClientName { get; set; }
        public string? ClientEmail { get; set; }
        public string? ClientCity { get; set; }
        public string? ClientState { get; set; }
        public string? CaregiverName { get; set; }
        public string? CaregiverEmail { get; set; }
        public string? CaregiverCity { get; set; }
        public string? CaregiverState { get; set; }
        public string? SkillLevel { get; set; }
        public decimal? HourlyRate { get; set; }
        public string? ServiceType { get; set; }
        public DateTime OccurrenceDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string? RecurrenceRule { get; set; }
        public bool? IsAvailable { get; set; }
        public string? ComplianceStatus { get; set; }
    }

    public class ScheduleConflict
    {
        public string Type { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
        public string ClientName { get; set; } = string.Empty;
        public string Severity { get; set; } = "Medium";
    }

    public class NewScheduleRequest
    {
        public int ScheduleId { get; set; }
        public int PatternId { get; set; }
        public int CaregiverId { get; set; }
        public string ClientName { get; set; } = string.Empty;
        public string CaregiverName { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string RecurrenceRule { get; set; } = string.Empty;
        public string? ServiceType { get; set; }
        public string ClientLocation { get; set; } = string.Empty;
    }

    public enum DeletionStrategyType
    {
        ExceptionList,
        SplitPattern
    }

    public class PatternSplitInfo
    {
        public DateTime RangeStart { get; set; }
        public DateTime RangeEnd { get; set; }
        public string RecurrenceRule { get; set; } = string.Empty;
    }

    public class DeletionStrategy
    {
        public DeletionStrategyType StrategyType { get; set; }
        public string StrategyName { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public List<PatternSplitInfo>? SplitPoints { get; set; }
    }

    public class BatchScheduleInfo
    {
        public List<ScheduleInfo> NearbySchedules { get; set; } = new();
        public CaregiverConstraints CaregiverConstraints { get; set; } = new();
        public List<ClientAuthorization> ClientAuthorizations { get; set; } = new();
        public DateTime WindowStart { get; set; }
        public DateTime WindowEnd { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
    }
}