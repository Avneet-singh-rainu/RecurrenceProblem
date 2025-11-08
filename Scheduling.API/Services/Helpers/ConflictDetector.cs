using Scheduling.API.Models;

namespace Scheduling.API.Services.Helpers;

/// <summary>
/// Helper class containing individual conflict detection methods.
/// Each method checks for a specific type of conflict and returns a list of ConflictResult.
/// </summary>
public static class ConflictDetector
{
    private const bool COUNT_OVERNIGHT_ON_CURRENT_DAY = false; // Mirror from main service

    // CHECK 0: Distance conflict
    public static List<ConflictResult> CheckDistanceConflict(
        MaterializedShift shift, 
        CaregiverData caregiverData, 
        string caregiverHomeLocation, 
        double distanceFromPrevious)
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
    public static List<ConflictResult> CheckComplianceConflict(
        MaterializedShift shift, 
        CaregiverData caregiverData)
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
    public static List<ConflictResult> CheckClientPreferencesConflict(
        MaterializedShift shift, 
        CaregiverData caregiverData)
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
    public static List<ConflictResult> CheckUnavailabilityConflict(
        MaterializedShift shift, 
        CaregiverData caregiverData)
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
    public static List<ConflictResult> CheckTimeOverlapConflict(
        MaterializedShift shift, 
        Dictionary<DateTime, List<PatternData>> patternsByDateLookup, 
        Dictionary<int, string> scheduleClientMap, 
        List<MaterializedShift> overnightShiftsFromPreviousDay)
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
    public static List<ConflictResult> CheckDailyHourLimitConflict(
        MaterializedShift shift, 
        CaregiverData caregiverData)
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
    public static List<ConflictResult> CheckWeeklyHourLimitConflict(
        MaterializedShift shift, 
        CaregiverData caregiverData)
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
}
