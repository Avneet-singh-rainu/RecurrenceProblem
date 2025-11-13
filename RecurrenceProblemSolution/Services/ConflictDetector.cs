using Microsoft.Extensions.Configuration;
using Npgsql;
using RecurrenceProblemSolution.Models;
using System;
using System.Collections.Generic;
using System.Linq;

public static class ConflictDetector
{
    private const bool COUNT_OVERNIGHT_ON_CURRENT_DAY = true; // Mirror from main service

    // CHECK 0: Distance conflict
    public static List<ConflictResult> CheckDistanceConflict(MaterializedShift shift, CaregiverData caregiverData, string caregiverHomeLocation, double distanceFromPrevious)
    {
        var conflicts = new List<ConflictResult>();
        if (!caregiverData.MaxDistanceMiles.HasValue || distanceFromPrevious <= caregiverData.MaxDistanceMiles.Value)
            return conflicts;

        conflicts.Add(new ConflictResult
        {
            Type = ConflictType.DistanceConstraint,
            Description = $"Distance from previous location ({distanceFromPrevious:F1} miles) exceeds limit ({caregiverData.MaxDistanceMiles.Value:F1} miles)",
            AffectedDate = shift.Date,
            CaregiverName = shift.CaregiverName,
            ClientName = shift.ClientName,
            Severity = "Medium"
        });
        return conflicts;
    }

    // CHECK 1: Compliance conflict
    public static List<ConflictResult> CheckComplianceConflict(MaterializedShift shift, CaregiverData caregiverData)
    {
        var conflicts = new List<ConflictResult>();
        DateTime? earliestExpiry = null;
        string? expiryType = null;
        bool isOvernightShift = shift.EndTime < shift.StartTime;
        var datesToCheck = new List<DateTime> { shift.Date };
        if (isOvernightShift && !COUNT_OVERNIGHT_ON_CURRENT_DAY)
        {
            datesToCheck.Add(shift.Date.AddDays(1));
        }
        foreach (var dateToCheck in datesToCheck)
        {
            if (caregiverData.LicenseExpiry.HasValue && dateToCheck >= caregiverData.LicenseExpiry.Value)
            {
                if (!earliestExpiry.HasValue || caregiverData.LicenseExpiry.Value < earliestExpiry.Value)
                {
                    earliestExpiry = caregiverData.LicenseExpiry.Value;
                    expiryType = "License";
                }
            }
            if (caregiverData.InsuranceExpiry.HasValue && dateToCheck >= caregiverData.InsuranceExpiry.Value)
            {
                if (!earliestExpiry.HasValue || caregiverData.InsuranceExpiry.Value < earliestExpiry.Value)
                {
                    earliestExpiry = caregiverData.InsuranceExpiry.Value;
                    expiryType = "Insurance";
                }
            }
            if (caregiverData.CertificationExpiry.HasValue && dateToCheck >= caregiverData.CertificationExpiry.Value)
            {
                if (!earliestExpiry.HasValue || caregiverData.CertificationExpiry.Value < earliestExpiry.Value)
                {
                    earliestExpiry = caregiverData.CertificationExpiry.Value;
                    expiryType = "Certification";
                }
            }
        }
        if (earliestExpiry.HasValue && expiryType != null)
        {
            conflicts.Add(new ConflictResult
            {
                Type = ConflictType.CaregiverComplianceExpired,
                Description = $"{expiryType} expired on {earliestExpiry.Value:yyyy-MM-dd}",
                AffectedDate = shift.Date,
                CaregiverName = shift.CaregiverName,
                ClientName = shift.ClientName,
                Severity = "High"
            });
        }
        return conflicts;
    }

    // CHECK 2: Client Preferences conflict
    public static List<ConflictResult> CheckClientPreferencesConflict(MaterializedShift shift, CaregiverData caregiverData)
    {
        var conflicts = new List<ConflictResult>();
        if (!caregiverData.NotPreferredClients.Contains(shift.ClientName))
            return conflicts;

        conflicts.Add(new ConflictResult
        {
            Type = ConflictType.CaregiverNotPreferred,
            Description = $"Caregiver has marked client '{shift.ClientName}' as not preferred",
            AffectedDate = shift.Date,
            CaregiverName = shift.CaregiverName,
            ClientName = shift.ClientName,
            Severity = "Medium"
        });
        return conflicts;
    }

    // CHECK 3: Unavailability conflict
    public static List<ConflictResult> CheckUnavailabilityConflict(MaterializedShift shift, CaregiverData caregiverData)
    {
        var conflicts = new List<ConflictResult>();
        foreach (var unavailability in caregiverData.UnavailablePeriods)
        {
            if (shift.Date < unavailability.StartDate || shift.Date > unavailability.EndDate)
                continue;
            bool hasTimeConflict = false;
            if (unavailability.StartTime.HasValue && unavailability.EndTime.HasValue)
            {
                if (shift.StartTime < unavailability.EndTime.Value &&
                    shift.EndTime > unavailability.StartTime.Value)
                {
                    hasTimeConflict = true;
                }
            }
            else
            {
                hasTimeConflict = true;
            }
            if (hasTimeConflict)
            {
                var timeDetail = (unavailability.StartTime.HasValue && unavailability.EndTime.HasValue)
                    ? $" ({unavailability.StartTime.Value:hh\\:mm}-{unavailability.EndTime.Value:hh\\:mm})"
                    : " (all day)";
                conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.CaregiverNotAvailable,
                    Description = $"Caregiver unavailable{timeDetail}: {unavailability.Reason}",
                    AffectedDate = shift.Date,
                    CaregiverName = shift.CaregiverName,
                    ClientName = shift.ClientName,
                    Severity = "High"
                });
            }
        }
        return conflicts;
    }

    // CHECK 4: Time Overlap conflict
    public static List<ConflictResult> CheckTimeOverlapConflict(MaterializedShift shift, Dictionary<DateTime, List<PatternData>> patternsByDateLookup, Dictionary<int, string> scheduleClientMap, List<MaterializedShift> overnightShiftsFromPreviousDay)
    {
        var conflicts = new List<ConflictResult>();
        // Same-day patterns
        if (patternsByDateLookup.TryGetValue(shift.Date, out var patternsOnThisDate))
        {
            foreach (var pattern in patternsOnThisDate)
            {
                bool newIsOvernight = shift.EndTime < shift.StartTime;
                TimeSpan newDayStart = shift.StartTime;
                TimeSpan newDayEnd = newIsOvernight ? TimeSpan.FromHours(24.0) : shift.EndTime;
                bool patIsOvernight = pattern.EndTime < pattern.StartTime;
                TimeSpan patDayStart = pattern.StartTime;
                TimeSpan patDayEnd = patIsOvernight ? TimeSpan.FromHours(24.0) : pattern.EndTime;
                bool timesOverlap = newDayStart < patDayEnd && patDayStart < newDayEnd;
                bool timesAdjacent = shift.EndTime == pattern.StartTime ||
                                    shift.StartTime == pattern.EndTime;
                if (timesOverlap || timesAdjacent)
                {
                    string conflictType = timesAdjacent ? "adjacent (no break)" : "overlapping";
                    string existingClientName = scheduleClientMap.GetValueOrDefault(pattern.ScheduleId, "Unknown");
                    conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.ScheduleOverlap,
                        Description = $"New task has {conflictType} time with existing shift on {shift.Date:yyyy-MM-dd}: " +
                                    $"New: {shift.StartTime:hh\\:mm}-{shift.EndTime:hh\\:mm}, " +
                                    $"Existing: {pattern.StartTime:hh\\:mm}-{pattern.EndTime:hh\\:mm} " +
                                    $"(Schedule {pattern.ScheduleId}, Pattern {pattern.PatternId}, Client: {existingClientName})",
                        AffectedDate = shift.Date,
                        CaregiverName = shift.CaregiverName,
                        ClientName = existingClientName,
                        Severity = "High"
                    });
                }
            }
        }
        // Overnight from previous day
        foreach (var overnightShift in overnightShiftsFromPreviousDay)
        {
            bool overlapsWithMorningPortion = shift.StartTime < overnightShift.EndTime;
            bool adjacentToMorningPortion = shift.StartTime == overnightShift.EndTime;
            if (overlapsWithMorningPortion || adjacentToMorningPortion)
            {
                string conflictType = adjacentToMorningPortion ? "adjacent (no break)" : "overlapping";
                string existingClientName = scheduleClientMap.GetValueOrDefault(overnightShift.ScheduleId, "Unknown");
                conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.ScheduleOverlap,
                    Description = $"New task has {conflictType} time with overnight shift from previous day on {shift.Date:yyyy-MM-dd}: " +
                                $"New: {shift.StartTime:hh\\:mm}-{shift.EndTime:hh\\:mm}, " +
                                $"Existing: {overnightShift.StartTime:hh\\:mm}-{overnightShift.EndTime:hh\\:mm} " +
                                $"(Schedule {overnightShift.ScheduleId}, Pattern {overnightShift.PatternId}, Client: {existingClientName})",
                    AffectedDate = shift.Date,
                    CaregiverName = shift.CaregiverName,
                    ClientName = existingClientName,
                    Severity = "High"
                });
            }
        }
        return conflicts;
    }

    // CHECK 5: Daily Hour Limit conflict
    public static List<ConflictResult> CheckDailyHourLimitConflict(MaterializedShift shift, CaregiverData caregiverData)
    {
        var conflicts = new List<ConflictResult>();
        if (shift.CumulativeDailyHours <= caregiverData.MaxDailyHours)
            return conflicts;

        conflicts.Add(new ConflictResult
        {
            Type = ConflictType.ExceedsDailyHourLimit,
            Description = $"Daily hours {shift.CumulativeDailyHours:F1}h exceed limit {caregiverData.MaxDailyHours}h",
            AffectedDate = shift.Date,
            CaregiverName = shift.CaregiverName,
            ClientName = shift.ClientName,
            Severity = "High"
        });
        return conflicts;
    }

    // CHECK 6: Weekly Hour Limit conflict
    public static List<ConflictResult> CheckWeeklyHourLimitConflict(MaterializedShift shift, CaregiverData caregiverData)
    {
        var conflicts = new List<ConflictResult>();
        if (shift.CumulativeWeeklyHours <= caregiverData.MaxWeeklyHours)
            return conflicts;

        conflicts.Add(new ConflictResult
        {
            Type = ConflictType.ExceedsWeeklyHourLimit,
            Description = $"Weekly hours {shift.CumulativeWeeklyHours:F1}h exceed limit {caregiverData.MaxWeeklyHours}h (week starting {shift.WeekStartDate:yyyy-MM-dd})",
            AffectedDate = shift.Date,
            CaregiverName = shift.CaregiverName,
            ClientName = shift.ClientName,
            Severity = "High"
        });
        return conflicts;
    }

    public static List<ConflictResult> CheckAuthorizationLimitConflict(
    MaterializedShift shift,
    List<ClientAuthorization> authorizations,
    double shiftDurationHours,
    List<MaterializedShift> allShifts,
    DayOfWeek weekStartDay)                 // NEW
    {
        var conflicts = new List<ConflictResult>();
        if (authorizations == null || !authorizations.Any()) return conflicts;

        var newShifts = allShifts.Where(s => s.IsNewSchedule).ToList();
        if (!newShifts.Any()) return conflicts;

        // ---- build window totals for the *new* pattern only ----
        var daily = new Dictionary<DateTime, double>();
        var weekly = new Dictionary<string, double>();
        var monthly = new Dictionary<string, double>();
        var yearly = new Dictionary<int, double>();

        foreach (var s in newShifts)
        {
            var day = s.Date.Date;
            var week = GetWeekStartDate(s.Date, weekStartDay).ToString("yyyy-MM-dd");
            var month = s.Date.ToString("yyyy-MM");
            var year = s.Date.Year;

            daily[day] = daily.GetValueOrDefault(day) + s.DurationHours;
            weekly[week] = weekly.GetValueOrDefault(week) + s.DurationHours;
            monthly[month] = monthly.GetValueOrDefault(month) + s.DurationHours;
            yearly[year] = yearly.GetValueOrDefault(year) + s.DurationHours;
        }

        foreach (var auth in authorizations)
        {
            if (shift.Date.Date < auth.AuthStart.Date || shift.Date.Date > auth.AuthEnd.Date)
                continue;

            double used = 0;
            string unit = (auth.LimitUnit ?? "").ToLower();

            if (auth.LimitType.Equals("hours", StringComparison.OrdinalIgnoreCase))
            {
                used = unit switch
                {
                    "daily" => daily.GetValueOrDefault(shift.Date.Date),
                    "weekly" => weekly.GetValueOrDefault(GetWeekStartDate(shift.Date, weekStartDay).ToString("yyyy-MM-dd")),
                    "monthly" => monthly.GetValueOrDefault(shift.Date.ToString("yyyy-MM")),
                    "yearly" => yearly.GetValueOrDefault(shift.Date.Year),
                    _ => 0
                };
            }
            else if (auth.LimitType.Equals("visits", StringComparison.OrdinalIgnoreCase))
            {
                int visits = unit switch
                {
                    "daily" => newShifts.Count(s => s.Date.Date == shift.Date.Date),
                    "weekly" => newShifts.Count(s => GetWeekStartDate(s.Date, weekStartDay) == GetWeekStartDate(shift.Date, weekStartDay)),
                    "monthly" => newShifts.Count(s => s.Date.ToString("yyyy-MM") == shift.Date.ToString("yyyy-MM")),
                    "yearly" => newShifts.Count(s => s.Date.Year == shift.Date.Year),
                    _ => 0
                };
                if (visits > auth.LimitValue)
                {
                    conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.AuthorizationLimitExceeded,
                        Description = $"Visit limit exceeded: {visits} > {auth.LimitValue} ({auth.ServiceType}, {unit})",
                        Severity = "High",
                        AffectedDate = shift.Date,
                        ClientName = shift.ClientName
                    });
                }
                continue;
            }

            if (used > auth.LimitValue)
            {
                conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.AuthorizationLimitExceeded,
                    Description = $"Authorization limit exceeded: {used:F1}h > {auth.LimitValue}h ({auth.ServiceType}, {unit})",
                    Severity = "High",
                    AffectedDate = shift.Date,
                    ClientName = shift.ClientName
                });
            }
        }

        return conflicts;
    }

    public static List<ConflictResult> CheckTimeOverlapWithAdjacentShifts(
 MaterializedShift current,
 List<MaterializedShift> allShifts,
 int currentIndex)
    {
        var conflicts = new List<ConflictResult>();
        if (!current.IsNewSchedule) return conflicts;

        // Helper: Normalize shift to [Start, End) in minutes from midnight
        static (int StartMin, int EndMin, bool IsOvernight) Normalize(MaterializedShift s)
        {
            int start = (int)s.StartTime.TotalMinutes;
            int end = (int)s.EndTime.TotalMinutes;
            bool overnight = end < start;
            if (overnight) end += 1440; // 24*60
            return (start, end, overnight);
        }

        var (currStart, currEnd, currOvernight) = Normalize(current);

        // Check previous shift
        if (currentIndex > 0)
        {
            var prev = allShifts[currentIndex - 1];
            if (!prev.IsNewSchedule)
            {
                var (prevStart, prevEnd, prevOvernight) = Normalize(prev);

                // Case 1: Same day
                if (prev.Date.Date == current.Date.Date)
                {
                    if (IntervalsOverlap(currStart, currEnd, prevStart, prevEnd))
                        conflicts.Add(CreateOverlap(current, prev, "overlapping", "same day (prev)"));
                    else if (currStart == prevEnd || prevStart == currEnd)
                        conflicts.Add(CreateOverlap(current, prev, "adjacent (no break)", "same day (prev)"));
                }
                // Case 2: Previous day overnight → current day
                else if (prev.Date.Date == current.Date.Date.AddDays(-1) && prevOvernight)
                {
                    int overlapStart = Math.Max(currStart, 0);
                    int overlapEnd = Math.Min(currEnd, prevEnd);
                    if (overlapStart < overlapEnd)
                        conflicts.Add(CreateOverlap(current, prev, "overlapping", "overnight from previous day"));
                    else if (currStart == prevEnd % 1440)
                        conflicts.Add(CreateOverlap(current, prev, "adjacent (no break)", "overnight from previous day"));
                }
            }
        }

        // Check next shift
        if (currentIndex < allShifts.Count - 1)
        {
            var next = allShifts[currentIndex + 1];
            if (!next.IsNewSchedule)
            {
                var (nextStart, nextEnd, nextOvernight) = Normalize(next);

                // Case 3: Same day
                if (next.Date.Date == current.Date.Date)
                {
                    if (IntervalsOverlap(currStart, currEnd, nextStart, nextEnd))
                        conflicts.Add(CreateOverlap(current, next, "overlapping", "same day (next)"));
                    else if (currEnd == nextStart || nextEnd == currStart)
                        conflicts.Add(CreateOverlap(current, next, "adjacent (no break)", "same day (next)"));
                }
                // Case 4: Current day overnight → next day
                else if (next.Date.Date == current.Date.Date.AddDays(1) && currOvernight)
                {
                    int overlapStart = Math.Max(0, nextStart);
                    int overlapEnd = Math.Min(currEnd - 1440, nextEnd);
                    if (overlapStart < overlapEnd)
                        conflicts.Add(CreateOverlap(current, next, "overlapping", "overnight to next day"));
                    else if ((currEnd - 1440) == nextStart)
                        conflicts.Add(CreateOverlap(current, next, "adjacent (no break)", "overnight to next day"));
                }
            }
        }

        return conflicts;
    }

    // Helper: Do two intervals [a1,a2) and [b1,b2) overlap?
    private static bool IntervalsOverlap(int a1, int a2, int b1, int b2)
    {
        return a1 < b2 && b1 < a2;
    }

    private static ConflictResult CreateOverlap(
        MaterializedShift newShift, MaterializedShift existing,
        string type, string context)
    {
        return new ConflictResult
        {
            Type = ConflictType.ScheduleOverlap,
            Description = $"New task has {type} time with existing shift {context} on {newShift.Date:yyyy-MM-dd}: " +
                        $"New: {newShift.StartTime:hh\\:mm}-{newShift.EndTime:hh\\:mm}, " +
                        $"Existing: {existing.StartTime:hh\\:mm}-{existing.EndTime:hh\\:mm} " +
                        $"(Schedule {existing.ScheduleId}, Pattern {existing.PatternId}, Client: {existing.ClientName})",
            AffectedDate = newShift.Date,
            CaregiverName = newShift.CaregiverName,
            ClientName = existing.ClientName,
            Severity = "High"
        };
    }

    public static List<ConflictResult> CheckDailyHourLimitConflict(
    MaterializedShift shift,
    CaregiverData caregiverData,
    Dictionary<DateTime, double> dailyHoursDict)
    {
        var conflicts = new List<ConflictResult>();
        var totalDaily = dailyHoursDict.GetValueOrDefault(shift.Date.Date, 0.0);

        if (totalDaily > caregiverData.MaxDailyHours)
        {
            conflicts.Add(new ConflictResult
            {
                Type = ConflictType.ExceedsDailyHourLimit,
                Description = $"Daily hours {totalDaily:F1}h exceed limit {caregiverData.MaxDailyHours}h",
                AffectedDate = shift.Date,
                CaregiverName = shift.CaregiverName,
                ClientName = shift.ClientName,
                Severity = "High"
            });
        }
        return conflicts;
    }

    public static List<ConflictResult> CheckWeeklyHourLimitConflict(
    MaterializedShift shift,
    CaregiverData caregiverData,
    Dictionary<string, double> weeklyHoursDict,
    DayOfWeek weekStartDay)
    {
        var conflicts = new List<ConflictResult>();
        var weekStart = GetWeekStartDate(shift.Date, weekStartDay);
        var weekKey = weekStart.ToString("yyyy-MM-dd");
        var totalWeekly = weeklyHoursDict.GetValueOrDefault(weekKey, 0.0);

        if (totalWeekly > caregiverData.MaxWeeklyHours)
        {
            conflicts.Add(new ConflictResult
            {
                Type = ConflictType.ExceedsWeeklyHourLimit,
                Description = $"Weekly hours {totalWeekly:F1}h exceed limit {caregiverData.MaxWeeklyHours}h (week starting {weekStart:yyyy-MM-dd})",
                AffectedDate = shift.Date,
                CaregiverName = shift.CaregiverName,
                ClientName = shift.ClientName,
                Severity = "High"
            });
        }
        return conflicts;
    }

 

    private static DateTime GetWeekStartDate(DateTime date, DayOfWeek weekStartDay)
    {
        int daysFromWeekStart = ((int)date.DayOfWeek - (int)weekStartDay + 7) % 7;
        return date.AddDays(-daysFromWeekStart).Date;
    }
    public static List<ConflictResult> CheckAuthorizationLimitConflict(
     MaterializedShift shift,
     List<ClientAuthorization> authorizations,
     // pre-filled usage
     Dictionary<DateTime, double> dailyHours,
     Dictionary<string, double> weeklyHours,
     Dictionary<string, double> monthlyHours,
     Dictionary<int, double> yearlyHours,
     Dictionary<DateTime, int> dailyVisits,
     Dictionary<string, int> weeklyVisits,
     Dictionary<string, int> monthlyVisits,
     Dictionary<int, int> yearlyVisits,
     DayOfWeek weekStartDay)
    {
        var conflicts = new List<ConflictResult>();
        if (authorizations == null || !authorizations.Any()) return conflicts;

        var weekKey = GetWeekStartDate(shift.Date, weekStartDay).ToString("yyyy-MM-dd");
        var monthKey = shift.Date.ToString("yyyy-MM");
        var yearKey = shift.Date.Year;

        foreach (var auth in authorizations)
        {
            if (shift.Date.Date < auth.AuthStart.Date || shift.Date.Date > auth.AuthEnd.Date)
                continue;

            string unit = (auth.LimitUnit ?? "").Trim().ToLower();

            if (auth.LimitType.Equals("hours", StringComparison.OrdinalIgnoreCase))
            {
                double used = unit switch
                {
                    "daily" => dailyHours.GetValueOrDefault(shift.Date.Date),
                    "weekly" => weeklyHours.GetValueOrDefault(weekKey),
                    "monthly" => monthlyHours.GetValueOrDefault(monthKey),
                    "yearly" => yearlyHours.GetValueOrDefault(yearKey),
                    _ => 0
                };

                if (used > auth.LimitValue)
                    conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.AuthorizationLimitExceeded,
                        Description = $"Auth limit exceeded: {used:F1}h > {auth.LimitValue}h ({auth.ServiceType}, {unit})",
                        Severity = "High",
                        AffectedDate = shift.Date,
                        ClientName = shift.ClientName
                    });
            }
            else if (auth.LimitType.Equals("visits", StringComparison.OrdinalIgnoreCase))
            {
                int used = unit switch
                {
                    "daily" => dailyVisits.GetValueOrDefault(shift.Date.Date),
                    "weekly" => weeklyVisits.GetValueOrDefault(weekKey),
                    "monthly" => monthlyVisits.GetValueOrDefault(monthKey),
                    "yearly" => yearlyVisits.GetValueOrDefault(yearKey),
                    _ => 0
                };

                if (used > auth.LimitValue)
                    conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.AuthorizationLimitExceeded,
                        Description = $"Visit limit exceeded: {used} > {auth.LimitValue} ({auth.ServiceType}, {unit})",
                        Severity = "High",
                        AffectedDate = shift.Date,
                        ClientName = shift.ClientName
                    });
            }
        }
        return conflicts;
    }
}