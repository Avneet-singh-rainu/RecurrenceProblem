using System;

namespace RecurrenceProblemSolution.Models
{
    /// <summary>
    /// Represents a scheduled task (interval) for a caregiver.
    /// The date range (StartDate..EndDate) is the inclusive date span during which
    /// the task applies. StartTime and EndTime represent the daily time interval.
    /// </summary>
    //public class TaskInterval
    //{
    //    /// <summary>Primary key of the task record.</summary>
    //    public int Id { get; set; }

    //    /// <summary>Identifier of the caregiver who owns the task.</summary>
    //    public int CaregiverId { get; set; }

    //    /// <summary>Human readable caregiver name (for display).</summary>
    //    public string CaregiverName { get; set; } = string.Empty;

    //    /// <summary>Start date of the task (inclusive).</summary>
    //    public DateTime StartDate { get; set; }

    //    /// <summary>End date of the task (inclusive).</summary>
    //    public DateTime EndDate { get; set; }

    //    /// <summary>Daily start time for the task.</summary>
    //    public TimeSpan StartTime { get; set; }

    //    /// <summary>Daily end time for the task.</summary>
    //    public TimeSpan EndTime { get; set; }
    //}

    public class TaskInterval
    {
        public int Id { get; set; }
        public int CaregiverId { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
        public string CaretakerName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }

        // Optional conflict-related properties
        public int CaretakerId { get; set; }
        public int? LocationId { get; set; }
        public string? ShiftType { get; set; }
        public string? TaskType { get; set; }
        public int? RoomId { get; set; }
        public string? Zone { get; set; }
    }

}
