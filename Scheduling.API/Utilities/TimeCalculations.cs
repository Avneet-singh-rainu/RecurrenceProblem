namespace Scheduling.API.Utilities;

/// <summary>
/// Provides time-related calculations for scheduling
/// </summary>
public static class TimeCalculations
{
    /// <summary>
    /// Calculates total hours between two times
    /// </summary>
    public static decimal CalculateHours(TimeOnly startTime, TimeOnly endTime)
    {
        var duration = endTime - startTime;
        
        // Handle overnight shifts
        if (duration.Ticks < 0)
        {
            duration = duration.Add(TimeSpan.FromHours(24));
        }

        return (decimal)duration.TotalHours;
    }

    /// <summary>
    /// Calculates total hours for a schedule occurrence
    /// </summary>
    public static decimal CalculateTotalHours(DateTime occurrenceDate, TimeOnly startTime, TimeOnly endTime)
    {
        return CalculateHours(startTime, endTime);
    }

    /// <summary>
    /// Checks if two time ranges overlap
    /// </summary>
    public static bool TimesOverlap(TimeOnly start1, TimeOnly end1, TimeOnly start2, TimeOnly end2)
    {
        // Handle overnight shifts
        bool overnight1 = end1 < start1;
        bool overnight2 = end2 < start2;

        if (!overnight1 && !overnight2)
        {
            // Both are same-day shifts
            return start1 < end2 && start2 < end1;
        }
        
        if (overnight1 && overnight2)
        {
            // Both are overnight - they always overlap
            return true;
        }

        if (overnight1)
        {
            // First shift is overnight (wraps midnight)
            // Check if start2-end2 overlaps with start1-23:59 OR 00:00-end1
            return (start2 >= start1 || end2 <= end1 || start2 < end2);
        }
        else
        {
            // Second shift is overnight (wraps midnight)
            return (start1 >= start2 || end1 <= end2 || start1 < end1);
        }
    }

    /// <summary>
    /// Checks if a date falls within a date range (inclusive)
    /// </summary>
    public static bool DateInRange(DateTime date, DateTime startDate, DateTime? endDate)
    {
        if (endDate == null)
            return date >= startDate;
            
        return date >= startDate && date <= endDate.Value;
    }

    /// <summary>
    /// Checks if two date ranges overlap
    /// </summary>
    public static bool DateRangesOverlap(DateTime start1, DateTime? end1, DateTime start2, DateTime? end2)
    {
        DateTime effectiveEnd1 = end1 ?? DateTime.MaxValue;
        DateTime effectiveEnd2 = end2 ?? DateTime.MaxValue;

        return start1 <= effectiveEnd2 && start2 <= effectiveEnd1;
    }

    /// <summary>
    /// Gets the week number of a date
    /// </summary>
    public static int GetWeekNumber(DateTime date)
    {
        var startOfYear = new DateTime(date.Year, 1, 1);
        var days = (date - startOfYear).Days;
        return (days / 7) + 1;
    }

    /// <summary>
    /// Gets the start and end dates of a week containing the given date
    /// </summary>
    public static (DateTime Start, DateTime End) GetWeekRange(DateTime date)
    {
        int daysSinceMonday = ((int)date.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        DateTime weekStart = date.AddDays(-daysSinceMonday).Date;
        DateTime weekEnd = weekStart.AddDays(6);
        
        return (weekStart, weekEnd);
    }

    /// <summary>
    /// Calculates total hours for multiple schedule occurrences
    /// </summary>
    public static decimal CalculateTotalHoursForOccurrences(
        List<DateTime> occurrences, 
        TimeOnly startTime, 
        TimeOnly endTime)
    {
        decimal totalHours = 0;
        decimal hoursPerOccurrence = CalculateHours(startTime, endTime);

        foreach (var occurrence in occurrences)
        {
            totalHours += hoursPerOccurrence;
        }

        return totalHours;
    }

    /// <summary>
    /// Gets daily hours for a caregiver on a specific date
    /// </summary>
    public static decimal GetDailyHours(
        List<(TimeOnly StartTime, TimeOnly EndTime)> schedules)
    {
        decimal totalHours = 0;

        foreach (var schedule in schedules)
        {
            totalHours += CalculateHours(schedule.StartTime, schedule.EndTime);
        }

        return totalHours;
    }

    /// <summary>
    /// Gets weekly hours for a caregiver in a given week
    /// </summary>
    public static decimal GetWeeklyHours(
        Dictionary<DateTime, List<(TimeOnly StartTime, TimeOnly EndTime)>> weekSchedules)
    {
        decimal totalHours = 0;

        foreach (var daySchedules in weekSchedules.Values)
        {
            totalHours += GetDailyHours(daySchedules);
        }

        return totalHours;
    }

    /// <summary>
    /// Formats a duration in hours to a human-readable string
    /// </summary>
    public static string FormatHours(decimal hours)
    {
        int wholeHours = (int)hours;
        int minutes = (int)((hours - wholeHours) * 60);

        if (minutes == 0)
            return $"{wholeHours}h";
        
        return $"{wholeHours}h {minutes}m";
    }

    /// <summary>
    /// Parses a time string in various formats (HH:mm, H:mm am/pm, etc.)
    /// </summary>
    public static TimeOnly? ParseTime(string timeString)
    {
        if (string.IsNullOrWhiteSpace(timeString))
            return null;

        if (TimeOnly.TryParse(timeString, out var time))
            return time;

        return null;
    }

    /// <summary>
    /// Validates that end time is after start time (accounting for overnight shifts)
    /// </summary>
    public static bool IsValidTimeRange(TimeOnly startTime, TimeOnly endTime, bool allowOvernight = true)
    {
        if (!allowOvernight && endTime <= startTime)
            return false;

        // Overnight shifts are valid
        return true;
    }

    /// <summary>
    /// Calculates minutes between two times
    /// </summary>
    public static int CalculateMinutes(TimeOnly startTime, TimeOnly endTime)
    {
        var duration = endTime - startTime;
        
        // Handle overnight shifts
        if (duration.Ticks < 0)
        {
            duration = duration.Add(TimeSpan.FromHours(24));
        }

        return (int)duration.TotalMinutes;
    }

    /// <summary>
    /// Gets the next occurrence of a specific day of the week
    /// </summary>
    public static DateTime GetNextDayOfWeek(DateTime fromDate, DayOfWeek dayOfWeek)
    {
        int daysUntilTarget = ((int)dayOfWeek - (int)fromDate.DayOfWeek + 7) % 7;
        if (daysUntilTarget == 0)
            daysUntilTarget = 7; // Move to next week if already on that day
            
        return fromDate.AddDays(daysUntilTarget);
    }
}
