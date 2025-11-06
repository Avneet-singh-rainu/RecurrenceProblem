using System;
using System.Collections.Generic;
using System.Linq;
using RecurrenceProblemSolution.Models;

namespace RecurrenceProblemSolution.Services
{
    /// <summary>
    /// Unified conflict detection pipeline
    /// SUPER OPTIMIZED: Single loop through NEW schedule dates, checks all conflict types
    /// </summary>
    public static class ConflictDetectionPipelines
    {
        private const DayOfWeek WEEK_START_DAY = DayOfWeek.Wednesday;

        // Context class with pre-built dictionaries for O(1) lookups
        public class DetectionContext
        {
            // New schedule info
            public CaregiverData CaregiverData { get; set; } = null!;
            public NewScheduleRequest NewScheduleRequest { get; set; } = null!;
            public List<DateTime> NewScheduleDates { get; set; } = new(); // Ordered list for iteration
            public double NewTaskDurationHours { get; set; }
            public DateTime RangeStart { get; set; }
            public DateTime RangeEnd { get; set; }
            
            // Pre-built dictionaries for O(1) lookups (built during materialization)
            public Dictionary<DateTime, double> DailyHoursLookup { get; set; } = new(); // date -> existing daily hours
            public Dictionary<DateTime, double> WeeklyHoursLookup { get; set; } = new(); // week start date -> weekly hours for that week
            public Dictionary<DateTime, List<MaterializedShift>> ShiftsByDateLookup { get; set; } = new(); // date -> list of shifts on that date
            
            // Results
            public List<ConflictResult> Conflicts { get; set; } = new();
            public int ComplianceIssues { get; set; }
            public int PreferenceIssues { get; set; }
            public int UnavailabilityIssues { get; set; }
            public int OverlapIssues { get; set; }
            public int DailyLimitIssues { get; set; }
            public int WeeklyLimitIssues { get; set; }
        }

        /// <summary>
        /// UNIFIED PIPELINE: Single loop through NEW dates, checks ALL conflict types
        /// This is the most efficient approach - ONE loop instead of 6 separate loops
        /// </summary>
        public static void DetectAllConflicts(DetectionContext ctx)
        {
            // Pre-check: Is client not preferred? (do once, not per date)
            bool clientNotPreferred = ctx.CaregiverData.NotPreferredClients.Contains(ctx.NewScheduleRequest.ClientName);

            // Track which weeks we've reported for weekly limits
            var reportedWeeksForWeeklyLimit = new HashSet<DateTime>();

            // 🚀 SINGLE LOOP through all NEW schedule dates
            foreach (var newDate in ctx.NewScheduleDates)
            {
                // ===================================================================
                // CHECK 1: COMPLIANCE (License/Insurance/Certification expiry)
                // ===================================================================
                DateTime? earliestExpiry = null;
                string? expiryType = null;

                if (ctx.CaregiverData.LicenseExpiry.HasValue && newDate >= ctx.CaregiverData.LicenseExpiry.Value)
                {
                    earliestExpiry = ctx.CaregiverData.LicenseExpiry.Value;
                    expiryType = "License";
                }

                if (ctx.CaregiverData.InsuranceExpiry.HasValue && newDate >= ctx.CaregiverData.InsuranceExpiry.Value)
                {
                    if (!earliestExpiry.HasValue || ctx.CaregiverData.InsuranceExpiry.Value < earliestExpiry.Value)
                    {
                        earliestExpiry = ctx.CaregiverData.InsuranceExpiry.Value;
                        expiryType = "Insurance";
                    }
                }

                if (ctx.CaregiverData.CertificationExpiry.HasValue && newDate >= ctx.CaregiverData.CertificationExpiry.Value)
                {
                    if (!earliestExpiry.HasValue || ctx.CaregiverData.CertificationExpiry.Value < earliestExpiry.Value)
                    {
                        earliestExpiry = ctx.CaregiverData.CertificationExpiry.Value;
                        expiryType = "Certification";
                    }
                }

                if (earliestExpiry.HasValue && expiryType != null)
                {
                    ctx.Conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.CaregiverComplianceExpired,
                        Description = $"{expiryType} expired on {earliestExpiry.Value:yyyy-MM-dd}",
                        AffectedDate = newDate,
                        CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                        ClientName = ctx.NewScheduleRequest.ClientName,
                        Severity = "High"
                    });
                    ctx.ComplianceIssues++;
                }

                // ===================================================================
                // CHECK 2: PREFERENCES (Client not preferred)
                // ===================================================================
                if (clientNotPreferred)
                {
                    ctx.Conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.CaregiverNotPreferred,
                        Description = $"Caregiver has marked client '{ctx.NewScheduleRequest.ClientName}' as not preferred",
                        AffectedDate = newDate,
                        CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                        ClientName = ctx.NewScheduleRequest.ClientName,
                        Severity = "Medium"
                    });
                    ctx.PreferenceIssues++;
                }

                // ===================================================================
                // CHECK 3: UNAVAILABILITY (Caregiver unavailable periods)
                // ===================================================================
                foreach (var unavailability in ctx.CaregiverData.UnavailablePeriods)
                {
                    if (newDate < unavailability.StartDate || newDate > unavailability.EndDate)
                        continue;

                    bool hasTimeConflict = false;

                    if (unavailability.StartTime.HasValue && unavailability.EndTime.HasValue)
                    {
                        // Check time overlap with new schedule
                        if (ctx.NewScheduleRequest.StartTime < unavailability.EndTime.Value &&
                            ctx.NewScheduleRequest.EndTime > unavailability.StartTime.Value)
                        {
                            hasTimeConflict = true;
                        }
                    }
                    else
                    {
                        // Full day unavailable
                        hasTimeConflict = true;
                    }

                    if (hasTimeConflict)
                    {
                        var timeDetail = (unavailability.StartTime.HasValue && unavailability.EndTime.HasValue)
                            ? $" ({unavailability.StartTime.Value:hh\\:mm}-{unavailability.EndTime.Value:hh\\:mm})"
                            : " (all day)";

                        ctx.Conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.CaregiverNotAvailable,
                            Description = $"Caregiver unavailable{timeDetail}: {unavailability.Reason}",
                            AffectedDate = newDate,
                            CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                            ClientName = ctx.NewScheduleRequest.ClientName,
                            Severity = "High"
                        });
                        ctx.UnavailabilityIssues++;
                    }
                }

                // ===================================================================
                // CHECK 4: TIME OVERLAP (with existing shifts on same date)
                // ===================================================================
                if (ctx.ShiftsByDateLookup.TryGetValue(newDate, out var existingShifts))
                {
                    foreach (var existingShift in existingShifts)
                    {
                        bool timesOverlap = ctx.NewScheduleRequest.StartTime < existingShift.EndTime &&
                                           ctx.NewScheduleRequest.EndTime > existingShift.StartTime;
                        bool timesAdjacent = ctx.NewScheduleRequest.EndTime == existingShift.StartTime ||
                                            ctx.NewScheduleRequest.StartTime == existingShift.EndTime;

                        if (timesOverlap || timesAdjacent)
                        {
                            string conflictType = timesAdjacent ? "adjacent (no break)" : "overlapping";

                            ctx.Conflicts.Add(new ConflictResult
                            {
                                Type = ConflictType.ScheduleOverlap,
                                Description = $"New task has {conflictType} time with existing shift on {newDate:yyyy-MM-dd}: " +
                                            $"New task: {ctx.NewScheduleRequest.StartTime:hh\\:mm}-{ctx.NewScheduleRequest.EndTime:hh\\:mm}, " +
                                            $"Existing shift: {existingShift.StartTime:hh\\:mm}-{existingShift.EndTime:hh\\:mm} " +
                                            $"(Schedule {existingShift.ScheduleId}, Client: {existingShift.ClientName})",
                                AffectedDate = newDate,
                                CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                                ClientName = existingShift.ClientName,
                                Severity = "High"
                            });
                            ctx.OverlapIssues++;
                        }
                    }
                }

                // ===================================================================
                // CHECK 5: DAILY HOUR LIMIT
                // ===================================================================
                double existingDailyHours = ctx.DailyHoursLookup.TryGetValue(newDate, out var dailyHours) ? dailyHours : 0.0;
                double totalDailyHours = existingDailyHours + ctx.NewTaskDurationHours;

                if (totalDailyHours > ctx.CaregiverData.MaxDailyHours)
                {
                    ctx.Conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.ExceedsDailyHourLimit,
                        Description = $"Daily hours {totalDailyHours:F1}h exceed limit {ctx.CaregiverData.MaxDailyHours}h " +
                                     $"(existing: {existingDailyHours:F1}h + new task: {ctx.NewTaskDurationHours:F1}h)",
                        AffectedDate = newDate,
                        CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                        Severity = "High"
                    });
                    ctx.DailyLimitIssues++;
                }

                // ===================================================================
                // CHECK 6: WEEKLY HOUR LIMIT (report once per week)
                // ===================================================================
                DateTime weekStart = GetWeekStartDate(newDate, WEEK_START_DAY);

                if (!reportedWeeksForWeeklyLimit.Contains(weekStart))
                {
                    double existingWeeklyHours = ctx.WeeklyHoursLookup.TryGetValue(weekStart, out var weeklyHours) ? weeklyHours : 0.0;
                    
                    // Count how many NEW tasks fall in this week
                    int newTasksThisWeek = ctx.NewScheduleDates.Count(d => GetWeekStartDate(d, WEEK_START_DAY) == weekStart);
                    double newTaskHoursThisWeek = newTasksThisWeek * ctx.NewTaskDurationHours;
                    
                    double totalWeeklyHours = existingWeeklyHours + newTaskHoursThisWeek;

                    if (totalWeeklyHours > ctx.CaregiverData.MaxWeeklyHours)
                    {
                        reportedWeeksForWeeklyLimit.Add(weekStart);

                        ctx.Conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.ExceedsWeeklyHourLimit,
                            Description = $"Weekly hours {totalWeeklyHours:F1}h exceed limit {ctx.CaregiverData.MaxWeeklyHours}h " +
                                         $"(existing: {existingWeeklyHours:F1}h + {newTasksThisWeek} new task(s): {newTaskHoursThisWeek:F1}h) " +
                                         $"(week starting {weekStart:yyyy-MM-dd})",
                            AffectedDate = newDate,
                            CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                            Severity = "High"
                        });
                        ctx.WeeklyLimitIssues++;
                    }
                }
            }
        }

        /// <summary>
        /// PIPELINE 1: Detect compliance conflicts (License, Insurance, Certification expiry)
        /// OPTIMIZED: Only loops through NEW schedule dates
        /// </summary>
        public static void DetectComplianceConflicts(DetectionContext ctx)
        {
            // Only loop through NEW schedule dates
            foreach (var newDate in ctx.NewScheduleDates)
            {
                DateTime? earliestExpiry = null;
                string? expiryType = null;

                // Check license expiry
                if (ctx.CaregiverData.LicenseExpiry.HasValue && newDate >= ctx.CaregiverData.LicenseExpiry.Value)
                {
                    earliestExpiry = ctx.CaregiverData.LicenseExpiry.Value;
                    expiryType = "License";
                }

                // Check insurance expiry
                if (ctx.CaregiverData.InsuranceExpiry.HasValue && newDate >= ctx.CaregiverData.InsuranceExpiry.Value)
                {
                    if (!earliestExpiry.HasValue || ctx.CaregiverData.InsuranceExpiry.Value < earliestExpiry.Value)
                    {
                        earliestExpiry = ctx.CaregiverData.InsuranceExpiry.Value;
                        expiryType = "Insurance";
                    }
                }

                // Check certification expiry
                if (ctx.CaregiverData.CertificationExpiry.HasValue && newDate >= ctx.CaregiverData.CertificationExpiry.Value)
                {
                    if (!earliestExpiry.HasValue || ctx.CaregiverData.CertificationExpiry.Value < earliestExpiry.Value)
                    {
                        earliestExpiry = ctx.CaregiverData.CertificationExpiry.Value;
                        expiryType = "Certification";
                    }
                }

                if (earliestExpiry.HasValue && expiryType != null)
                {
                    ctx.Conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.CaregiverComplianceExpired,
                        Description = $"{expiryType} expired on {earliestExpiry.Value:yyyy-MM-dd}",
                        AffectedDate = newDate,
                        CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                        ClientName = ctx.NewScheduleRequest.ClientName,
                        Severity = "High"
                    });
                    ctx.ComplianceIssues++;
                }
            }
        }

        /// <summary>
        /// PIPELINE 2: Detect client preference conflicts
        /// OPTIMIZED: Only loops through NEW schedule dates
        /// </summary>
        public static void DetectPreferenceConflicts(DetectionContext ctx)
        {
            // Check if caregiver has marked this client as not preferred
            if (!ctx.CaregiverData.NotPreferredClients.Contains(ctx.NewScheduleRequest.ClientName))
                return;

            // Add conflict for each NEW schedule date
            foreach (var newDate in ctx.NewScheduleDates)
            {
                ctx.Conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.CaregiverNotPreferred,
                    Description = $"Caregiver has marked client '{ctx.NewScheduleRequest.ClientName}' as not preferred",
                    AffectedDate = newDate,
                    CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                    ClientName = ctx.NewScheduleRequest.ClientName,
                    Severity = "Medium"
                });
                ctx.PreferenceIssues++;
            }
        }

        /// <summary>
        /// PIPELINE 3: Detect unavailability conflicts
        /// OPTIMIZED: Only loops through NEW schedule dates
        /// </summary>
        public static void DetectUnavailabilityConflicts(DetectionContext ctx)
        {
            // Only loop through NEW schedule dates
            foreach (var newDate in ctx.NewScheduleDates)
            {
                foreach (var unavailability in ctx.CaregiverData.UnavailablePeriods)
                {
                    if (newDate < unavailability.StartDate || newDate > unavailability.EndDate)
                        continue;

                    bool hasTimeConflict = false;

                    if (unavailability.StartTime.HasValue && unavailability.EndTime.HasValue)
                    {
                        // Check time overlap with new schedule
                        if (ctx.NewScheduleRequest.StartTime < unavailability.EndTime.Value &&
                            ctx.NewScheduleRequest.EndTime > unavailability.StartTime.Value)
                        {
                            hasTimeConflict = true;
                        }
                    }
                    else
                    {
                        // Full day unavailable
                        hasTimeConflict = true;
                    }

                    if (hasTimeConflict)
                    {
                        var timeDetail = (unavailability.StartTime.HasValue && unavailability.EndTime.HasValue)
                            ? $" ({unavailability.StartTime.Value:hh\\:mm}-{unavailability.EndTime.Value:hh\\:mm})"
                            : " (all day)";

                        ctx.Conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.CaregiverNotAvailable,
                            Description = $"Caregiver unavailable{timeDetail}: {unavailability.Reason}",
                            AffectedDate = newDate,
                            CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                            ClientName = ctx.NewScheduleRequest.ClientName,
                            Severity = "High"
                        });
                        ctx.UnavailabilityIssues++;
                    }
                }
            }
        }

        /// <summary>
        /// PIPELINE 4: Detect time overlap conflicts with existing shifts
        /// OPTIMIZED: Only loops through NEW schedule dates, uses ShiftsByDateLookup
        /// </summary>
        public static void DetectTimeOverlapConflicts(DetectionContext ctx)
        {
            // Only loop through NEW schedule dates
            foreach (var newDate in ctx.NewScheduleDates)
            {
                // Use dictionary lookup to get existing shifts on this date
                if (!ctx.ShiftsByDateLookup.TryGetValue(newDate, out var existingShifts))
                    continue; // No existing shifts on this date

                // Check time overlap with each existing shift
                foreach (var existingShift in existingShifts)
                {
                    bool timesOverlap = ctx.NewScheduleRequest.StartTime < existingShift.EndTime &&
                                       ctx.NewScheduleRequest.EndTime > existingShift.StartTime;
                    bool timesAdjacent = ctx.NewScheduleRequest.EndTime == existingShift.StartTime ||
                                        ctx.NewScheduleRequest.StartTime == existingShift.EndTime;

                    if (timesOverlap || timesAdjacent)
                    {
                        string conflictType = timesAdjacent ? "adjacent (no break)" : "overlapping";

                        ctx.Conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.ScheduleOverlap,
                            Description = $"New task has {conflictType} time with existing shift on {newDate:yyyy-MM-dd}: " +
                                        $"New task: {ctx.NewScheduleRequest.StartTime:hh\\:mm}-{ctx.NewScheduleRequest.EndTime:hh\\:mm}, " +
                                        $"Existing shift: {existingShift.StartTime:hh\\:mm}-{existingShift.EndTime:hh\\:mm} " +
                                        $"(Schedule {existingShift.ScheduleId}, Client: {existingShift.ClientName})",
                            AffectedDate = newDate,
                            CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                            ClientName = existingShift.ClientName,
                            Severity = "High"
                        });
                        ctx.OverlapIssues++;
                    }
                }
            }
        }

        /// <summary>
        /// PIPELINE 5: Detect daily hour limit violations
        /// OPTIMIZED: Only loops through NEW schedule dates, uses DailyHoursLookup for O(1) access
        /// </summary>
        public static void DetectDailyHourLimitConflicts(DetectionContext ctx)
        {
            // Only loop through NEW schedule dates
            foreach (var newDate in ctx.NewScheduleDates)
            {
                // Dictionary lookup for existing daily hours (O(1))
                double existingDailyHours = ctx.DailyHoursLookup.TryGetValue(newDate, out var hours) ? hours : 0.0;
                
                // Add new task hours
                double totalDailyHours = existingDailyHours + ctx.NewTaskDurationHours;

                // Check if exceeds limit
                if (totalDailyHours > ctx.CaregiverData.MaxDailyHours)
                {
                    ctx.Conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.ExceedsDailyHourLimit,
                        Description = $"Daily hours {totalDailyHours:F1}h exceed limit {ctx.CaregiverData.MaxDailyHours}h " +
                                     $"(existing: {existingDailyHours:F1}h + new task: {ctx.NewTaskDurationHours:F1}h)",
                        AffectedDate = newDate,
                        CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                        Severity = "High"
                    });
                    ctx.DailyLimitIssues++;
                }
            }
        }

        /// <summary>
        /// PIPELINE 6: Detect weekly hour limit violations
        /// OPTIMIZED: Only loops through NEW schedule dates, uses WeeklyHoursLookup for O(1) access
        /// </summary>
        public static void DetectWeeklyHourLimitConflicts(DetectionContext ctx)
        {
            // Track which weeks we've already reported
            var reportedWeeks = new HashSet<DateTime>();

            // Only loop through NEW schedule dates
            foreach (var newDate in ctx.NewScheduleDates)
            {
                DateTime weekStart = GetWeekStartDate(newDate, WEEK_START_DAY);

                // Only report once per week
                if (reportedWeeks.Contains(weekStart))
                    continue;

                // Dictionary lookup for existing weekly hours (O(1))
                double existingWeeklyHours = ctx.WeeklyHoursLookup.TryGetValue(weekStart, out var hours) ? hours : 0.0;
                
                // Count how many NEW tasks fall in this week
                int newTasksThisWeek = ctx.NewScheduleDates.Count(d => GetWeekStartDate(d, WEEK_START_DAY) == weekStart);
                double newTaskHoursThisWeek = newTasksThisWeek * ctx.NewTaskDurationHours;
                
                // Calculate total weekly hours
                double totalWeeklyHours = existingWeeklyHours + newTaskHoursThisWeek;

                // Check if exceeds limit
                if (totalWeeklyHours > ctx.CaregiverData.MaxWeeklyHours)
                {
                    reportedWeeks.Add(weekStart);

                    ctx.Conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.ExceedsWeeklyHourLimit,
                        Description = $"Weekly hours {totalWeeklyHours:F1}h exceed limit {ctx.CaregiverData.MaxWeeklyHours}h " +
                                     $"(existing: {existingWeeklyHours:F1}h + {newTasksThisWeek} new task(s): {newTaskHoursThisWeek:F1}h) " +
                                     $"(week starting {weekStart:yyyy-MM-dd})",
                        AffectedDate = newDate,
                        CaregiverName = ctx.NewScheduleRequest.CaregiverName,
                        Severity = "High"
                    });
                    ctx.WeeklyLimitIssues++;
                }
            }
        }

        // Helper: Calculate week start date
        private static DateTime GetWeekStartDate(DateTime date, DayOfWeek weekStartDay)
        {
            int daysFromWeekStart = ((int)date.DayOfWeek - (int)weekStartDay + 7) % 7;
            return date.AddDays(-daysFromWeekStart).Date;
        }
    }
}
