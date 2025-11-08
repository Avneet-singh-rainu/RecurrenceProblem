namespace Scheduling.API.Utilities;

/// <summary>
/// Materializes recurrence patterns into individual date occurrences
/// </summary>
public static class RecurrenceMaterializer
{
    /// <summary>
    /// Materializes a recurrence rule into a list of dates within the specified range
    /// </summary>
    /// <param name="startDate">Start date of the range</param>
    /// <param name="endDate">End date of the range</param>
    /// <param name="recurrenceRule">Recurrence rule in format "type interval options"</param>
    /// <returns>List of dates matching the recurrence pattern</returns>
    public static List<DateTime> Materialize(DateTime startDate, DateTime endDate, string recurrenceRule)
    {
        var dates = new List<DateTime>();
        
        if (string.IsNullOrWhiteSpace(recurrenceRule))
            return dates;

        // Remove quotes if present and trim
        recurrenceRule = recurrenceRule.Trim().Trim('"', '\'');
        
        var parts = recurrenceRule.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        
        if (parts.Length < 2)
            return dates;

        if (!int.TryParse(parts[0], out int type))
            return dates;

        if (!int.TryParse(parts[1], out int interval))
            interval = 1;

        int options = 0;
        if (parts.Length > 2 && int.TryParse(parts[2], out int opt))
            options = opt;

        switch (type)
        {
            case 1: // Single occurrence
                dates.Add(startDate);
                break;

            case 2: // Daily pattern
                dates = MaterializeDaily(startDate, endDate, interval, options);
                break;

            case 3: // Weekly pattern
                dates = MaterializeWeekly(startDate, endDate, interval, options);
                break;

            case 4: // Monthly pattern (future enhancement)
                dates = MaterializeMonthly(startDate, endDate, interval, options);
                break;

            default:
                // Unknown type, treat as single occurrence
                dates.Add(startDate);
                break;
        }

        return dates;
    }

    private static List<DateTime> MaterializeDaily(DateTime start, DateTime end, int interval, int mode)
    {
        var dates = new List<DateTime>();
        var current = start;

        while (current <= end)
        {
            // mode 0 = all days, mode 1 = weekdays only
            if (mode == 0 || (mode == 1 && IsWeekday(current)))
            {
                dates.Add(current);
            }
            current = current.AddDays(interval);
        }

        return dates;
    }

    private static List<DateTime> MaterializeWeekly(DateTime start, DateTime end, int interval, int daysOfWeek)
    {
        var dates = new List<DateTime>();
        var current = start;

        // daysOfWeek is a bitmask: 1234567 where 1=Sunday, 2=Monday, etc.
        var selectedDays = ParseDaysOfWeek(daysOfWeek);

        while (current <= end)
        {
            // Check each day of the current week
            for (int i = 0; i < 7; i++)
            {
                var checkDate = current.AddDays(i);
                if (checkDate > end)
                    break;

                int dayOfWeek = ((int)checkDate.DayOfWeek) + 1; // 1=Sunday, 2=Monday, etc.
                
                if (selectedDays.Contains(dayOfWeek) && checkDate >= start)
                {
                    dates.Add(checkDate);
                }
            }

            current = current.AddDays(7 * interval);
        }

        return dates.Distinct().OrderBy(d => d).ToList();
    }

    private static List<DateTime> MaterializeMonthly(DateTime start, DateTime end, int interval, int dayOfMonth)
    {
        var dates = new List<DateTime>();
        var current = start;

        while (current <= end)
        {
            try
            {
                // Use the specified day of month, or last day if not valid
                int day = dayOfMonth > 0 ? dayOfMonth : current.Day;
                int daysInMonth = DateTime.DaysInMonth(current.Year, current.Month);
                day = Math.Min(day, daysInMonth);

                var occurrenceDate = new DateTime(current.Year, current.Month, day);
                
                if (occurrenceDate >= start && occurrenceDate <= end)
                {
                    dates.Add(occurrenceDate);
                }
            }
            catch
            {
                // Skip invalid dates
            }

            current = current.AddMonths(interval);
        }

        return dates;
    }

    private static List<int> ParseDaysOfWeek(int daysOfWeek)
    {
        var days = new List<int>();
        string daysString = daysOfWeek.ToString();

        foreach (char c in daysString)
        {
            if (int.TryParse(c.ToString(), out int day) && day >= 1 && day <= 7)
            {
                days.Add(day);
            }
        }

        return days.Distinct().ToList();
    }

    private static bool IsWeekday(DateTime date)
    {
        return date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday;
    }

    /// <summary>
    /// Gets a human-readable description of a recurrence rule
    /// </summary>
    public static string GetRecurrenceDescription(string recurrenceRule)
    {
        if (string.IsNullOrWhiteSpace(recurrenceRule))
            return "No recurrence";

        recurrenceRule = recurrenceRule.Trim().Trim('"', '\'');
        var parts = recurrenceRule.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length < 2 || !int.TryParse(parts[0], out int type))
            return "Invalid recurrence rule";

        int.TryParse(parts[1], out int interval);
        int options = parts.Length > 2 && int.TryParse(parts[2], out int opt) ? opt : 0;

        return type switch
        {
            1 => "Single occurrence",
            2 when options == 0 => interval == 1 ? "Daily" : $"Every {interval} days",
            2 when options == 1 => interval == 1 ? "Every weekday" : $"Every {interval} weekdays",
            3 => $"Weekly on {GetDayNames(options)}",
            4 => interval == 1 ? "Monthly" : $"Every {interval} months",
            _ => "Custom recurrence"
        };
    }

    private static string GetDayNames(int daysOfWeek)
    {
        var days = ParseDaysOfWeek(daysOfWeek);
        var dayNames = new List<string>();
        
        var dayMap = new Dictionary<int, string>
        {
            { 1, "Sun" }, { 2, "Mon" }, { 3, "Tue" }, { 4, "Wed" },
            { 5, "Thu" }, { 6, "Fri" }, { 7, "Sat" }
        };

        foreach (var day in days.OrderBy(d => d))
        {
            if (dayMap.ContainsKey(day))
                dayNames.Add(dayMap[day]);
        }

        return string.Join(", ", dayNames);
    }
}
