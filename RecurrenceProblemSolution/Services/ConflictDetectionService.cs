using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Npgsql;
using RecurrenceProblemSolution.Models;
using RecurrenceProblemSolution.Repository;
namespace RecurrenceProblemSolution.Services
{
    public static class ConflictDetectionService
    {
        private const int WEEKLY_THRESHOLD_DAYS = 7;
        private static readonly DayOfWeek WEEK_START_DAY = DayOfWeek.Wednesday;
        // OVERNIGHT SHIFT CONFIGURATION
        // true = count overnight hours on CURRENT day (the day the shift starts)
        // false = split overnight hours across CURRENT and NEXT day
        private const bool COUNT_OVERNIGHT_ON_CURRENT_DAY = true;

        // SINGLE-PASS OPTIMIZED: Materialize and detect all conflicts in one loop
        // Simplified: Works with a single caregiver at a time
        // 
        // Time Complexity: O(P*O + N + D*P') where:
        //   - P = number of existing patterns
        //   - O = average occurrences per pattern in date range
        //   - N = number of new schedule occurrences
        //   - D = number of unique dates with shifts
        //   - P' = average patterns per date (for overlap checking)
        // 
        // Space Complexity: O(P*O + N + D) where:
        //   - P*O = all materialized existing occurrences stored in lookup dictionaries
        //   - N = new schedule shifts list
        //   - D = daily/weekly hours dictionaries
        public static (List<MaterializedShift> shifts, List<ConflictResult> conflicts) MaterializeAndDetectConflicts(
            NpgsqlConnection conn,
            List<PatternData> patterns,
            DateTime rangeStart,
            DateTime rangeEnd,
            CaregiverData caregiverData,
            NewScheduleRequest newScheduleRequest)
        {
            var overallStopwatch = Stopwatch.StartNew();
            var initialMemory = GC.GetTotalMemory(false);

            var allShifts = new List<MaterializedShift>();
            var conflicts = new List<ConflictResult>();

            Console.WriteLine("=== Starting Conflict Detection (New Approach) ===");
            Console.WriteLine($"New Schedule Range: {newScheduleRequest.StartDate:yyyy-MM-dd} to {newScheduleRequest.EndDate:yyyy-MM-dd}");

            // =========================================================================
            // STEP 1: Calculate extended range with ±7 days threshold
            // =========================================================================
            var step1Stopwatch = Stopwatch.StartNew();

            var extendedRangeStart = newScheduleRequest.StartDate.AddDays(-WEEKLY_THRESHOLD_DAYS);
            var extendedRangeEnd = newScheduleRequest.EndDate.AddDays(WEEKLY_THRESHOLD_DAYS);

            Console.WriteLine($"Extended Range: {extendedRangeStart:yyyy-MM-dd} to {extendedRangeEnd:yyyy-MM-dd}");

            // Load excluded dates
            var excludedDates = LoadExcludedDates(conn, extendedRangeStart, extendedRangeEnd);
            Console.WriteLine($"Loaded {excludedDates.Count} excluded dates");

            // Initialize dictionaries for tracking hours and patterns
            var dailyHoursDict = new Dictionary<DateTime, double>();
            var weeklyHoursDict = new Dictionary<string, double>();
            var patternsByDateLookup = new Dictionary<DateTime, List<PatternData>>();

            // Get client names for schedules
            var scheduleClientMap = ScheduleRepository.GetClientNamesForSchedules(
                conn,
                patterns.Select(p => p.ScheduleId).Distinct().ToList()
            );

            // Get caregiver's home location for distance calculations
            string caregiverHomeLocation = "28.7041,77.1025";

            step1Stopwatch.Stop();
            Console.WriteLine($"STEP 1 completed in {step1Stopwatch.ElapsedMilliseconds}ms - Extended range calculated, dictionaries initialized");

            // =========================================================================
            // STEP 2: Materialize EXISTING patterns and build dictionaries
            // =========================================================================
            var step2Stopwatch = Stopwatch.StartNew();

            Console.WriteLine($"Materializing {patterns.Count} existing patterns and building dictionaries...");

            foreach (var pattern in patterns)
            {
                // Materialize occurrences for this pattern
                var occurrences = RecurrenceMaterializer.Materialize(
                    pattern.StartDate,
                    pattern.EndDate,
                    pattern.RecurrenceRule
                );

                // Process each occurrence
                foreach (var occurrence in occurrences)
                {
                    // Skip if out of extended range
                    if (occurrence < extendedRangeStart || occurrence > extendedRangeEnd)
                        continue;

                    // Skip if excluded
                    if (excludedDates.Contains((pattern.ScheduleId, occurrence)))
                        continue;

                    // Add pattern to lookup for time overlap checking later
                    if (!patternsByDateLookup.ContainsKey(occurrence))
                        patternsByDateLookup[occurrence] = new List<PatternData>();
                    patternsByDateLookup[occurrence].Add(pattern);

                    // Calculate duration - handle overnight shifts
                    var startDateTime = occurrence.Date.Add(pattern.StartTime);
                    var endDateTime = occurrence.Date.Add(pattern.EndTime);

                    // If end time is before start time, it's an overnight shift
                    if (pattern.EndTime < pattern.StartTime)
                    {
                        endDateTime = endDateTime.AddDays(1); // Next day
                    }

                    var duration = (endDateTime - startDateTime).TotalHours;

                    // Handle overnight shifts based on configuration
                    if (pattern.EndTime < pattern.StartTime)
                    {
                        // OVERNIGHT SHIFT
                        if (COUNT_OVERNIGHT_ON_CURRENT_DAY)
                        {
                            // Option 1: Count ALL hours on CURRENT day (shift start date)
                            if (!dailyHoursDict.ContainsKey(occurrence.Date))
                                dailyHoursDict[occurrence.Date] = 0;
                            dailyHoursDict[occurrence.Date] += duration;
                        }
                        else
                        {
                            // Option 2: Split hours across CURRENT and NEXT day
                            var hoursOnCurrentDay = (occurrence.Date.AddDays(1) - startDateTime).TotalHours;
                            var hoursOnNextDay = (endDateTime - occurrence.Date.AddDays(1)).TotalHours;

                            if (!dailyHoursDict.ContainsKey(occurrence.Date))
                                dailyHoursDict[occurrence.Date] = 0;
                            dailyHoursDict[occurrence.Date] += hoursOnCurrentDay;

                            var nextDay = occurrence.Date.AddDays(1);
                            if (!dailyHoursDict.ContainsKey(nextDay))
                                dailyHoursDict[nextDay] = 0;
                            dailyHoursDict[nextDay] += hoursOnNextDay;
                        }
                    }
                    else
                    {
                        // NORMAL SHIFT - all hours on same day
                        if (!dailyHoursDict.ContainsKey(occurrence.Date))
                            dailyHoursDict[occurrence.Date] = 0;
                        dailyHoursDict[occurrence.Date] += duration;
                    }

                    // Add to weekly hours
                    var weekStart = GetWeekStartDate(occurrence.Date, WEEK_START_DAY);
                    var weekEnd = weekStart.AddDays(6);
                    var weekKey = $"{weekStart:yyyy-MM-dd}_{weekEnd:yyyy-MM-dd}";
                    if (!weeklyHoursDict.ContainsKey(weekKey))
                        weeklyHoursDict[weekKey] = 0;
                    weeklyHoursDict[weekKey] += duration;

                    // Get client location from pattern (fetched from database)
                    string clientName = scheduleClientMap.GetValueOrDefault(pattern.ScheduleId, "");
                    string clientLocation = pattern.ClientLocation;

                    // Create materialized shift
                    allShifts.Add(new MaterializedShift
                    {
                        Date = occurrence,
                        StartTime = pattern.StartTime,
                        EndTime = pattern.EndTime,
                        DurationHours = duration,
                        ScheduleId = pattern.ScheduleId,
                        PatternId = pattern.PatternId,
                        CaregiverId = pattern.CaregiverId,
                        CaregiverName = pattern.CaregiverName,
                        ClientName = clientName,
                        ClientLocation = clientLocation,
                        IsNewSchedule = false
                    });
                }
            }

            step2Stopwatch.Stop();
            Console.WriteLine($"STEP 2 completed in {step2Stopwatch.ElapsedMilliseconds}ms - Materialized {allShifts.Count} existing shifts");
            Console.WriteLine($"  Daily hours dict: {dailyHoursDict.Count} days, Weekly hours dict: {weeklyHoursDict.Count} weeks");

            // =========================================================================
            // STEP 3: Materialize NEW schedule and build weekly hours dictionary
            // =========================================================================
            var step3Stopwatch = Stopwatch.StartNew();

            var newScheduleOccurrences = RecurrenceMaterializer.Materialize(
                newScheduleRequest.StartDate,
                newScheduleRequest.EndDate,
                newScheduleRequest.RecurrenceRule
            )
            .Where(d => d >= extendedRangeStart && d <= extendedRangeEnd)
            .ToList();

            Console.WriteLine($"Materialized {newScheduleOccurrences.Count} occurrences for new schedule");

            // Calculate new schedule duration
            var newScheduleDuration = (newScheduleRequest.EndTime - newScheduleRequest.StartTime).TotalHours;
            if (newScheduleRequest.EndTime < newScheduleRequest.StartTime)
            {
                newScheduleDuration = (TimeSpan.FromDays(1) - newScheduleRequest.StartTime + newScheduleRequest.EndTime).TotalHours;
            }

            // Build weekly hours dictionary from daily hours (existing patterns)
            foreach (var dayEntry in dailyHoursDict)
            {
                var weekStart = GetWeekStartDate(dayEntry.Key, WEEK_START_DAY);
                var weekEnd = weekStart.AddDays(6);
                var weekKey = $"{weekStart:yyyy-MM-dd}_{weekEnd:yyyy-MM-dd}";
                if (!weeklyHoursDict.ContainsKey(weekKey))
                    weeklyHoursDict[weekKey] = 0;
                weeklyHoursDict[weekKey] += dayEntry.Value;
            }

            // Add new schedule hours to daily and weekly dictionaries
            foreach (var occurrence in newScheduleOccurrences)
            {
                // Add to daily hours
                if (COUNT_OVERNIGHT_ON_CURRENT_DAY)
                {
                    if (!dailyHoursDict.ContainsKey(occurrence.Date))
                        dailyHoursDict[occurrence.Date] = 0;
                    dailyHoursDict[occurrence.Date] += newScheduleDuration;
                }
                else
                {
                    // Split overnight hours
                    if (newScheduleRequest.EndTime < newScheduleRequest.StartTime)
                    {
                        var startDateTime = occurrence.Date.Add(newScheduleRequest.StartTime);
                        var midnightNextDay = occurrence.Date.AddDays(1);
                        var hoursOnCurrentDay = (midnightNextDay - startDateTime).TotalHours;

                        if (!dailyHoursDict.ContainsKey(occurrence.Date))
                            dailyHoursDict[occurrence.Date] = 0;
                        dailyHoursDict[occurrence.Date] += hoursOnCurrentDay;

                        var nextDay = occurrence.Date.AddDays(1);
                        var hoursOnNextDay = newScheduleDuration - hoursOnCurrentDay;
                        if (!dailyHoursDict.ContainsKey(nextDay))
                            dailyHoursDict[nextDay] = 0;
                        dailyHoursDict[nextDay] += hoursOnNextDay;
                    }
                    else
                    {
                        if (!dailyHoursDict.ContainsKey(occurrence.Date))
                            dailyHoursDict[occurrence.Date] = 0;
                        dailyHoursDict[occurrence.Date] += newScheduleDuration;
                    }
                }

                // Add to weekly hours
                var weekStart = GetWeekStartDate(occurrence.Date, WEEK_START_DAY);
                var weekEnd = weekStart.AddDays(6);
                var weekKey = $"{weekStart:yyyy-MM-dd}_{weekEnd:yyyy-MM-dd}";
                if (!weeklyHoursDict.ContainsKey(weekKey))
                    weeklyHoursDict[weekKey] = 0;
                weeklyHoursDict[weekKey] += newScheduleDuration;
            }

            Console.WriteLine($"Weekly hours dictionary contains {weeklyHoursDict.Count} weeks");
            Console.WriteLine($"Daily hours dictionary updated: {dailyHoursDict.Count} days");

            // Create new schedule shifts with pre-calculated cumulative values
            foreach (var occurrence in newScheduleOccurrences)
            {
                var startTime = newScheduleRequest.StartTime;
                var endTime = newScheduleRequest.EndTime;
                var weekStart = GetWeekStartDate(occurrence.Date, WEEK_START_DAY);
                var weekEnd = weekStart.AddDays(6);
                var weekKey = $"{weekStart:yyyy-MM-dd}_{weekEnd:yyyy-MM-dd}";

                // Get cumulative daily hours (already calculated)
                double dayTotalHours = dailyHoursDict.GetValueOrDefault(occurrence.Date, 0);
                // Get cumulative weekly hours (already calculated)
                double weeklyTotalHours = weeklyHoursDict.GetValueOrDefault(weekKey, 0);
                // Create materialized shift for new schedule
                var newShift = new MaterializedShift
                {
                    Date = occurrence,
                    StartTime = startTime,
                    EndTime = endTime,
                    DurationHours = newScheduleDuration,
                    CumulativeDailyHours = dayTotalHours,
                    CumulativeWeeklyHours = weeklyTotalHours,
                    WeekStartDate = weekStart,
                    ScheduleId = newScheduleRequest.ScheduleId,
                    PatternId = newScheduleRequest.PatternId,
                    CaregiverId = newScheduleRequest.CaregiverId,
                    CaregiverName = newScheduleRequest.CaregiverName,
                    ClientName = newScheduleRequest.ClientName,
                    ClientLocation = newScheduleRequest.ClientLocation?? "128.7041,77.1025",
                    IsNewSchedule = true
                };

                allShifts.Add(newShift);
            }

            step3Stopwatch.Stop();
            Console.WriteLine($"STEP 3 completed in {step3Stopwatch.ElapsedMilliseconds}ms - Built weekly hours dict and added {newScheduleOccurrences.Count} new shifts");

            // =========================================================================
            // STEP 4: Sort all shifts by Date, then StartTime
            // =========================================================================
            var step4Stopwatch = Stopwatch.StartNew();

            allShifts = allShifts
                .OrderBy(s => s.Date)
                .ThenBy(s => s.StartTime)
                .ToList();

            step4Stopwatch.Stop();
            Console.WriteLine($"STEP 4 completed in {step4Stopwatch.ElapsedMilliseconds}ms - Sorted {allShifts.Count} total shifts");

            // =========================================================================
            // STEP 5: Detect conflicts for new schedule shifts
            // =========================================================================
            var step5Stopwatch = Stopwatch.StartNew();
            Console.WriteLine($"Detecting conflicts for new schedule shifts (PatternId={newScheduleRequest.PatternId})...");

            foreach (var shift in allShifts.Where(s => s.IsNewSchedule))
            {
                // Calculate distance from previous shift
                double distanceFromPrevious = 0;

                if (shift.ClientLocation == "")
                {
                    shift.ClientLocation = "128.7041,77.1025";
                }
           
                // Find the previous shift in the sorted list
                int currentIndex = allShifts.IndexOf(shift);
                if (currentIndex > 0)
                {
                    var previousShift = allShifts[currentIndex - 1];
                    
                    // If previous shift is on the same day, calculate distance from its location
                    if (previousShift.Date == shift.Date)
                    {
                        distanceFromPrevious = CalculateDistance(previousShift.ClientLocation, shift.ClientLocation);
                    }
                    else
                    {
                        // Different day - calculate from caregiver's home location
                        distanceFromPrevious = CalculateDistance(caregiverHomeLocation, shift.ClientLocation);
                    }
                }
                else
                {
                    // First shift overall - calculate from home
                    distanceFromPrevious = CalculateDistance(caregiverHomeLocation, shift.ClientLocation);
                }

                // Only detect conflicts if PatternId = 0
                if (newScheduleRequest.PatternId == 0)
                {
                    // CHECK 0: Distance check (if caregiver has max distance limit)
                    if (caregiverData.MaxDistanceMiles.HasValue && distanceFromPrevious > caregiverData.MaxDistanceMiles.Value)
                    {
                        conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.DistanceConstraint, // You might want a new ConflictType for distance
                            Description = $"Distance from previous location ({distanceFromPrevious:F1} miles) exceeds limit ({caregiverData.MaxDistanceMiles.Value:F1} miles)",
                            AffectedDate = shift.Date,
                            CaregiverName = shift.CaregiverName,
                            ClientName = shift.ClientName,
                            Severity = "Medium"
                        });
                    }

                    // CHECK 1: Compliance (License/Insurance/Certification expiry)
                    DateTime? earliestExpiry = null;
                    string? expiryType = null;

                    if (caregiverData.LicenseExpiry.HasValue && shift.Date >= caregiverData.LicenseExpiry.Value)
                    {
                        earliestExpiry = caregiverData.LicenseExpiry.Value;
                        expiryType = "License";
                    }
                    if (caregiverData.InsuranceExpiry.HasValue && shift.Date >= caregiverData.InsuranceExpiry.Value)
                    {
                        if (!earliestExpiry.HasValue || caregiverData.InsuranceExpiry.Value < earliestExpiry.Value)
                        {
                            earliestExpiry = caregiverData.InsuranceExpiry.Value;
                            expiryType = "Insurance";
                        }
                    }
                    if (caregiverData.CertificationExpiry.HasValue && shift.Date >= caregiverData.CertificationExpiry.Value)
                    {
                        if (!earliestExpiry.HasValue || caregiverData.CertificationExpiry.Value < earliestExpiry.Value)
                        {
                            earliestExpiry = caregiverData.CertificationExpiry.Value;
                            expiryType = "Certification";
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

                    // CHECK 2: Client Preferences
                    if (caregiverData.NotPreferredClients.Contains(shift.ClientName))
                    {
                        conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.CaregiverNotPreferred,
                            Description = $"Caregiver has marked client '{shift.ClientName}' as not preferred",
                            AffectedDate = shift.Date,
                            CaregiverName = shift.CaregiverName,
                            ClientName = shift.ClientName,
                            Severity = "Medium"
                        });
                    }

                    // CHECK 3: Unavailability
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

                    // CHECK 4: Time Overlap with Existing Patterns
                    if (patternsByDateLookup.TryGetValue(shift.Date, out var patternsOnThisDate))
                    {
                        foreach (var pattern in patternsOnThisDate)
                        {
                            bool timesOverlap = shift.StartTime < pattern.EndTime &&
                                               shift.EndTime > pattern.StartTime;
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

                    // CHECK 5: Daily Hour Limit
                    if (shift.CumulativeDailyHours > caregiverData.MaxDailyHours)
                    {
                        conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.ExceedsDailyHourLimit,
                            Description = $"Daily hours {shift.CumulativeDailyHours:F1}h exceed limit {caregiverData.MaxDailyHours}h",
                            AffectedDate = shift.Date,
                            CaregiverName = shift.CaregiverName,
                            ClientName = shift.ClientName,
                            Severity = "High"
                        });
                    }

                    // CHECK 6: Weekly Hour Limit
                    if (shift.CumulativeWeeklyHours > caregiverData.MaxWeeklyHours)
                    {
                        conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.ExceedsWeeklyHourLimit,
                            Description = $"Weekly hours {shift.CumulativeWeeklyHours:F1}h exceed limit {caregiverData.MaxWeeklyHours}h (week starting {shift.WeekStartDate:yyyy-MM-dd})",
                            AffectedDate = shift.Date,
                            CaregiverName = shift.CaregiverName,
                            ClientName = shift.ClientName,
                            Severity = "High"
                        });
                    }
                }
            }

            step5Stopwatch.Stop();
            Console.WriteLine($"STEP 5 completed in {step5Stopwatch.ElapsedMilliseconds}ms - Calculated cumulative values and detected {conflicts.Count} conflicts");

            // =========================================================================
            // Summary
            // =========================================================================
            overallStopwatch.Stop();
            var finalMemory = GC.GetTotalMemory(false);
            var memoryUsed = Math.Max(0, finalMemory - initialMemory);

            Console.WriteLine("=== Materialization Summary ===");
            Console.WriteLine($"Total execution time: {overallStopwatch.ElapsedMilliseconds}ms");
            Console.WriteLine($"Memory used: {memoryUsed / 1024.0:F2} KB ({memoryUsed:N0} bytes)");
            Console.WriteLine($"Breakdown:");
            Console.WriteLine($"  - STEP 1 (Calculate range): {step1Stopwatch.ElapsedMilliseconds}ms");
            Console.WriteLine($"  - STEP 2 (Materialize existing): {step2Stopwatch.ElapsedMilliseconds}ms");
            Console.WriteLine($"  - STEP 3 (Materialize new): {step3Stopwatch.ElapsedMilliseconds}ms");
            Console.WriteLine($"  - STEP 4 (Sort all shifts): {step4Stopwatch.ElapsedMilliseconds}ms");
            Console.WriteLine($"  - STEP 5 (Calculate & detect conflicts): {step5Stopwatch.ElapsedMilliseconds}ms");
            Console.WriteLine($"Results:");
            Console.WriteLine($"  - Total shifts: {allShifts.Count}");
            Console.WriteLine($"  - Existing shifts: {allShifts.Count(s => !s.IsNewSchedule)}");
            Console.WriteLine($"  - New shifts: {allShifts.Count(s => s.IsNewSchedule)}");
            Console.WriteLine($"  - Conflicts detected: {conflicts.Count}");
            if (allShifts.Any())
            {
                Console.WriteLine($"  - Date range covered: {allShifts.Min(s => s.Date):yyyy-MM-dd} to {allShifts.Max(s => s.Date):yyyy-MM-dd}");
            }
            Console.WriteLine("==================================");

            // Print first 10 shifts for verification
            Console.WriteLine("\nFirst 10 shifts (sorted by date and time):");
            foreach (var shift in allShifts.Take(10))
            {
                var shiftType = shift.IsNewSchedule ? "[NEW]" : "[EXISTING]";
                Console.WriteLine($"  {shiftType} {shift.Date:yyyy-MM-dd} {shift.StartTime:hh\\:mm}-{shift.EndTime:hh\\:mm} " +
                                $"({shift.DurationHours:F1}h) - Caregiver: {shift.CaregiverName}, Schedule: {shift.ScheduleId}");
            }

            return (allShifts, conflicts);
        }

        // Helper: Calculate distance between two locations
        // Time Complexity: O(1) - Simple calculation or API call
        // Space Complexity: O(1) - Returns single value
        private static double CalculateDistance(string location1, string location2)
        {
            // If locations are the same, distance is 0
            if (string.IsNullOrWhiteSpace(location1) || string.IsNullOrWhiteSpace(location2))
                return 0;

            if (location1.Equals(location2, StringComparison.OrdinalIgnoreCase))
                return 0;

            // TODO: Parse lat/long from location strings (format: "lat,long" or address)
            // Example formats:
            // - "40.7128,-74.0060" (lat,long)
            // - "123 Main St, City, State ZIP"

            // Try to parse as lat/long coordinates
            var parts1 = location1.Split(',');
            var parts2 = location2.Split(',');

            if (parts1.Length == 2 && parts2.Length == 2 &&
                double.TryParse(parts1[0].Trim(), out double lat1) &&
                double.TryParse(parts1[1].Trim(), out double lon1) &&
                double.TryParse(parts2[0].Trim(), out double lat2) &&
                double.TryParse(parts2[1].Trim(), out double lon2))
            {
                // Calculate Haversine distance
                return CalculateHaversineDistance(lat1, lon1, lat2, lon2);
            }

            // If not coordinates, return a placeholder (would need geocoding API)
            // For now, return a small distance to avoid false conflicts
            return 5.0; // Default 5 miles
        }

        // Helper: Calculate Haversine distance between two lat/long coordinates
        private static double CalculateHaversineDistance(double lat1, double lon1, double lat2, double lon2)
        {
            const double R = 3958.8; // Earth radius in miles (use 6371 for kilometers)

            // Convert to radians
            double dLat = ToRadians(lat2 - lat1);
            double dLon = ToRadians(lon2 - lon1);
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                      Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                      Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            double c = 2 * Math.Asin(Math.Sqrt(a));

            return R * c;
        }

        private static double ToRadians(double degrees)
        {
            return degrees * Math.PI / 180.0;
        }
        // Helper: Load excluded dates from database
        private static HashSet<(int scheduleId, DateTime date)> LoadExcludedDates(
            NpgsqlConnection conn,
            DateTime rangeStart,
            DateTime rangeEnd)
        {
            var excludedDates = new HashSet<(int scheduleId, DateTime date)>();
            // Load from schedule_exceptions (deleted occurrences)
            try
            {
                string exceptionsSql = @"
                    SELECT schedule_id, occurrence_date
                    FROM schedule_exceptions
                    WHERE is_active = true
                      AND occurrence_date BETWEEN @start_date AND @end_date;
                ";
                using (var cmd = new NpgsqlCommand(exceptionsSql, conn))
                {
                    cmd.Parameters.AddWithValue("@start_date", rangeStart);
                    cmd.Parameters.AddWithValue("@end_date", rangeEnd);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        int scheduleId = reader.GetInt32(0);
                        DateTime occurrenceDate = reader.GetDateTime(1);
                        excludedDates.Add((scheduleId, occurrenceDate));
                    }
                }
            }
            catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P01")
            {
                Console.WriteLine("WARNING: schedule_exceptions table not found - skipping exception check");
            }
            // Load from shift_execution (completed/approved shifts)
            try
            {
                string executionSql = @"
                    SELECT schedule_id, shift_date
                    FROM shift_execution
                    WHERE status IN ('completed', 'no_show')
                      AND shift_date BETWEEN @start_date AND @end_date;
                ";
                using (var cmd = new NpgsqlCommand(executionSql, conn))
                {
                    cmd.Parameters.AddWithValue("@start_date", rangeStart);
                    cmd.Parameters.AddWithValue("@end_date", rangeEnd);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        int scheduleId = reader.GetInt32(0);
                        DateTime shiftDate = reader.GetDateTime(1);
                        excludedDates.Add((scheduleId, shiftDate));
                    }
                }
            }
            catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P01")
            {
                Console.WriteLine("WARNING: shift_execution table not found - skipping execution check");
            }
            return excludedDates;
        }
        // Helper: Calculate week start date
        // Time Complexity: O(1) - Simple arithmetic calculation
        // Space Complexity: O(1) - Returns single date
        private static DateTime GetWeekStartDate(DateTime date, DayOfWeek weekStartDay)
        {
            int daysFromWeekStart = ((int)date.DayOfWeek - (int)weekStartDay + 7) % 7;
            return date.AddDays(-daysFromWeekStart).Date;
        }
        // Recurrence materialization helper
        public static class RecurrenceMaterializer
        {
            // Time Complexity: 
            //   - One-time: O(1)
            //   - Daily: O(D/I) where D = days in range, I = interval
            //   - Weekly: O(W * N) where W = weeks in range, N = number of days per week
            // Space Complexity: O(O) where O = number of occurrences generated
            public static List<DateTime> Materialize(DateTime start, DateTime end, string rule)
            {
                var stopwatch = Stopwatch.StartNew();
                var initialMemory = GC.GetTotalMemory(false);
                var result = MaterializeInternal(start, end, rule);
                stopwatch.Stop();
                var finalMemory = GC.GetTotalMemory(false);
                // Only show detailed metrics for large results or slow operations
                if (result.Count > 50 || stopwatch.ElapsedMilliseconds > 10)
                {
                    var metrics = new PerformanceMetrics
                    {
                        ExecutionTimeMs = stopwatch.ElapsedMilliseconds,
                        MemoryUsedBytes = Math.Max(0, finalMemory - initialMemory),
                        TotalOccurrencesChecked = result.Count,
                        ConflictsFound = 0,
                        PhaseDescription = "Recurrence Materialization"
                    };
                    metrics.PrintMetrics();
                }
                return result;
            }
            private static List<DateTime> MaterializeInternal(DateTime start, DateTime end, string rule)
            {
                var result = new List<DateTime>();
                if (string.IsNullOrWhiteSpace(rule)) return result;
                // Clean the rule - remove quotes if present and trim
                string cleanRule = rule.Replace("'", "").Trim();
                string[] parts = cleanRule.Split(' ');
                if (parts.Length == 0) return result;
                int type = int.Parse(parts[0]);
                int interval = parts.Length > 1 ? int.Parse(parts[1]) : 1;
                switch (type)
                {
                    case 1:
                        result.Add(start);
                        break;
                    case 2:
                        int mode = parts.Length > 2 ? int.Parse(parts[2]) : 0; // 0=all days, 1=weekdays
                        for (DateTime d = start; d <= end; d = d.AddDays(interval))
                        {
                            if (mode == 0 || (mode == 1 && d.DayOfWeek >= DayOfWeek.Monday && d.DayOfWeek <= DayOfWeek.Friday))
                                result.Add(d);
                        }
                        break;
                    case 3:
                        int weekInterval = interval;
                        string days = parts.Length > 2 ? parts[2] : "1234567";
                        for (DateTime baseDate = start; baseDate <= end; baseDate = baseDate.AddDays(7 * weekInterval))
                        {
                            foreach (char c in days)
                            {
                                int dow = int.Parse(c.ToString());
                                DateTime occ = GetWeekday(baseDate, dow);
                                if (occ >= start && occ <= end)
                                    result.Add(occ);
                            }
                        }
                        break;
                }
                return result;
            }
            private static DateTime GetWeekday(DateTime baseDate, int dayNum)
            {
                int diff = (dayNum - (int)baseDate.DayOfWeek + 7) % 7;
                return baseDate.AddDays(diff);
            }
        }
    }
}