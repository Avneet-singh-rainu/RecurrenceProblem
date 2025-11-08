using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Npgsql;
using RecurrenceProblemSolution.Models;
using RecurrenceProblemSolution.Repository;

namespace RecurrenceProblemSolution.Services
{
    /// <summary>
    /// Service for detecting conflicts in caregiver schedules using recurrence patterns.
    /// Optimized for single-pass materialization and conflict detection.
    /// </summary>
    public static class ConflictDetectionService
    {
        private const int WEEKLY_THRESHOLD_DAYS = 7;
        private static readonly DayOfWeek WEEK_START_DAY = DayOfWeek.Friday;

        // OVERNIGHT SHIFT CONFIGURATION
        // true = count overnight hours on CURRENT day (the day the shift starts)
        // false = split overnight hours across CURRENT and NEXT day
        private const bool COUNT_OVERNIGHT_ON_CURRENT_DAY = false;

        /// <summary>
        /// Main method to materialize shifts and detect conflicts.
        /// Time Complexity: O(P*O + N log N + N * P') where P=patterns, O=occurrences/pattern, N=new occurrences, P'=patterns/date.
        /// Space Complexity: O(P*O + N + D) where D=unique dates/weeks.
        /// </summary>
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

            Printer.PrintHeader("Starting Conflict Detection (New Approach)", ConsoleColor.Cyan);
            Console.WriteLine($"New Schedule Range: {newScheduleRequest.StartDate:yyyy-MM-dd} to {newScheduleRequest.EndDate:yyyy-MM-dd}", ConsoleColor.White);

            // =========================================================================
            // STEP 1: Calculate extended range with ±7 days threshold
            // =========================================================================
            var step1Stopwatch = Stopwatch.StartNew();
            var extendedRangeStart = newScheduleRequest.StartDate.AddDays(-WEEKLY_THRESHOLD_DAYS);
            var extendedRangeEnd = newScheduleRequest.EndDate.AddDays(WEEKLY_THRESHOLD_DAYS);
            Printer.PrintStepInfo("Extended Range", $"{extendedRangeStart:yyyy-MM-dd} to {extendedRangeEnd:yyyy-MM-dd}", ConsoleColor.Blue);

            // Load excluded dates
            var excludedDates = LoadExcludedDates(conn, extendedRangeStart, extendedRangeEnd);
            Printer.PrintStepInfo("Loaded excluded dates", excludedDates.Count.ToString(), ConsoleColor.White);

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
            Printer.PrintStepCompleted("STEP 1", "Calculate range", step1Stopwatch.ElapsedMilliseconds, ConsoleColor.Green);

            // =========================================================================
            // STEP 2: Materialize EXISTING patterns and build dictionaries
            // =========================================================================
            var step2Stopwatch = Stopwatch.StartNew();
            Printer.PrintStepInfo("Materializing existing patterns", $"{patterns.Count} patterns and building dictionaries...", ConsoleColor.Blue);
            allShifts = MaterializeExistingPatterns(
                patterns, extendedRangeStart, extendedRangeEnd, excludedDates,
                dailyHoursDict, weeklyHoursDict, patternsByDateLookup, scheduleClientMap);
            step2Stopwatch.Stop();
            Printer.PrintStepCompleted("STEP 2", "Materialize existing", step2Stopwatch.ElapsedMilliseconds, ConsoleColor.Green);
            Printer.PrintStepInfo("Daily hours dict", $"{dailyHoursDict.Count} days, Weekly hours dict: {weeklyHoursDict.Count} weeks", ConsoleColor.White);

            // =========================================================================
            // STEP 3: Materialize NEW schedule and build weekly hours dictionary
            // =========================================================================
            var step3Stopwatch = Stopwatch.StartNew();
            var newScheduleOccurrences = MaterializeNewSchedule(newScheduleRequest, extendedRangeStart, extendedRangeEnd);
            Printer.PrintStepInfo("Materialized new occurrences", newScheduleOccurrences.Count.ToString(), ConsoleColor.Blue);

            var newScheduleDuration = CalculateShiftDuration(newScheduleRequest.StartTime, newScheduleRequest.EndTime);

            // Build weekly hours from daily (existing)
            BuildWeeklyFromDaily(dailyHoursDict, weeklyHoursDict, WEEK_START_DAY);

            // Add new schedule hours to dictionaries
            AddNewScheduleToDictionaries(newScheduleOccurrences, newScheduleDuration, dailyHoursDict, weeklyHoursDict, WEEK_START_DAY, newScheduleRequest);

            Printer.PrintStepInfo("Weekly hours dictionary", weeklyHoursDict.Count.ToString() + " weeks", ConsoleColor.White);
            Printer.PrintStepInfo("Daily hours dictionary updated", dailyHoursDict.Count.ToString() + " days", ConsoleColor.White);

            // Create new shifts with cumulatives
            var newShifts = CreateNewShifts(newScheduleOccurrences, newScheduleRequest, newScheduleDuration, dailyHoursDict, weeklyHoursDict, WEEK_START_DAY);
            allShifts.AddRange(newShifts);
            step3Stopwatch.Stop();
            Printer.PrintStepCompleted("STEP 3", "Materialize new", step3Stopwatch.ElapsedMilliseconds, ConsoleColor.Green);

            // =========================================================================
            // STEP 4: Sort all shifts by Date, then StartTime
            // =========================================================================
            var step4Stopwatch = Stopwatch.StartNew();
            allShifts = allShifts
                .OrderBy(s => s.Date)
                .ThenBy(s => s.StartTime)
                .ToList();
            step4Stopwatch.Stop();
            Printer.PrintStepCompleted("STEP 4", "Sort all shifts", step4Stopwatch.ElapsedMilliseconds, ConsoleColor.Green);
            Printer.PrintStepInfo("Total shifts sorted", allShifts.Count.ToString(), ConsoleColor.White);

            // =========================================================================
            // STEP 5: Detect conflicts for new schedule shifts (single-pass optimized)
            // =========================================================================
            var step5Stopwatch = Stopwatch.StartNew();
            Printer.PrintStepInfo("Detecting conflicts", $"for new schedule shifts (PatternId={newScheduleRequest.PatternId})...", ConsoleColor.Blue);

            var overnightShiftsFromPreviousDay = new List<MaterializedShift>();
            DateTime? prevDate = null;
            for (int i = 0; i < allShifts.Count; i++)
            {
                var shift = allShifts[i];
                if (!shift.IsNewSchedule) continue; // Skip existing shifts

                // Update overnight list if date changed
                if (prevDate == null || shift.Date != prevDate)
                {
                    var previousDay = shift.Date.AddDays(-1);
                    overnightShiftsFromPreviousDay = allShifts
                        .Where(s => !s.IsNewSchedule &&
                                   s.Date.Date == previousDay.Date &&
                                   s.EndTime < s.StartTime)
                        .ToList();
                    prevDate = shift.Date;
                }

                // Calculate distance from previous shift (implicit O(1) access via i)
                double distanceFromPrevious = CalculateDistanceFromPrevious(allShifts, i, shift, caregiverHomeLocation);

                // Only detect conflicts if PatternId = 0
                if (newScheduleRequest.PatternId == 0)
                {
                    // Delegate to separate methods
                    conflicts.AddRange(ConflictDetector.CheckDistanceConflict(shift, caregiverData, caregiverHomeLocation, distanceFromPrevious));
                    conflicts.AddRange(ConflictDetector.CheckComplianceConflict(shift, caregiverData));
                    conflicts.AddRange(ConflictDetector.CheckClientPreferencesConflict(shift, caregiverData));
                    conflicts.AddRange(ConflictDetector.CheckUnavailabilityConflict(shift, caregiverData));
                    conflicts.AddRange(ConflictDetector.CheckTimeOverlapConflict(shift, patternsByDateLookup, scheduleClientMap, overnightShiftsFromPreviousDay));
                    conflicts.AddRange(ConflictDetector.CheckDailyHourLimitConflict(shift, caregiverData));
                    conflicts.AddRange(ConflictDetector.CheckWeeklyHourLimitConflict(shift, caregiverData));
                }
            }
            step5Stopwatch.Stop();
            Printer.PrintStepCompleted("STEP 5", "Calculate & detect conflicts", step5Stopwatch.ElapsedMilliseconds, ConsoleColor.Green);

            PrintSummary(overallStopwatch, initialMemory, step1Stopwatch, step2Stopwatch, step3Stopwatch, step4Stopwatch, step5Stopwatch, allShifts, conflicts);
            return (allShifts, conflicts);
        }

        // =========================================================================
        // Helper Methods for Materialization and Calculation
        // =========================================================================

        /// <summary>
        /// Materializes existing patterns into shifts and populates dictionaries.
        /// </summary>
        private static List<MaterializedShift> MaterializeExistingPatterns(
            List<PatternData> patterns,
            DateTime extendedRangeStart,
            DateTime extendedRangeEnd,
            HashSet<(int, DateTime)> excludedDates,
            Dictionary<DateTime, double> dailyHoursDict,
            Dictionary<string, double> weeklyHoursDict,
            Dictionary<DateTime, List<PatternData>> patternsByDateLookup,
            Dictionary<int, string> scheduleClientMap)
        {
            var allShifts = new List<MaterializedShift>();
            foreach (var pattern in patterns)
            {
                var occurrences = RecurrenceMaterializer.Materialize(pattern.StartDate, pattern.EndDate, pattern.RecurrenceRule);
                foreach (var occurrence in occurrences)
                {
                    if (occurrence < extendedRangeStart || occurrence > extendedRangeEnd) continue;
                    if (excludedDates.Contains((pattern.ScheduleId, occurrence))) continue;

                    // Add to patterns lookup
                    if (!patternsByDateLookup.ContainsKey(occurrence))
                        patternsByDateLookup[occurrence] = new List<PatternData>();
                    patternsByDateLookup[occurrence].Add(pattern);

                    // Calculate duration and handle overnight
                    var startDateTime = occurrence.Date.Add(pattern.StartTime);
                    var endDateTime = occurrence.Date.Add(pattern.EndTime);
                    if (pattern.EndTime < pattern.StartTime)
                        endDateTime = endDateTime.AddDays(1);
                    var duration = (endDateTime - startDateTime).TotalHours;

                    // Accumulate daily hours
                    AccumulateDailyHours(occurrence.Date, duration, pattern.EndTime < pattern.StartTime, startDateTime, endDateTime, dailyHoursDict);

                    // Accumulate weekly hours
                    AccumulateWeeklyHours(occurrence.Date, duration, weeklyHoursDict, WEEK_START_DAY);

                    // Create shift
                    string clientName = scheduleClientMap.GetValueOrDefault(pattern.ScheduleId, "");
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
                        ClientLocation = pattern.ClientLocation,
                        IsNewSchedule = false
                    });
                }
            }
            return allShifts;
        }

        /// <summary>
        /// Accumulates daily hours, handling overnight splits.
        /// </summary>
        private static void AccumulateDailyHours(DateTime occurrenceDate, double duration, bool isOvernight, DateTime startDateTime, DateTime endDateTime, Dictionary<DateTime, double> dailyHoursDict)
        {
            if (isOvernight)
            {
                if (COUNT_OVERNIGHT_ON_CURRENT_DAY)
                {
                    dailyHoursDict.TryAdd(occurrenceDate, 0);
                    dailyHoursDict[occurrenceDate] += duration;
                }
                else
                {
                    var hoursOnCurrentDay = (occurrenceDate.AddDays(1) - startDateTime).TotalHours;
                    var hoursOnNextDay = duration - hoursOnCurrentDay;
                    dailyHoursDict.TryAdd(occurrenceDate, 0);
                    dailyHoursDict[occurrenceDate] += hoursOnCurrentDay;
                    var nextDay = occurrenceDate.AddDays(1);
                    dailyHoursDict.TryAdd(nextDay, 0);
                    dailyHoursDict[nextDay] += hoursOnNextDay;
                }
            }
            else
            {
                dailyHoursDict.TryAdd(occurrenceDate, 0);
                dailyHoursDict[occurrenceDate] += duration;
            }
        }

        /// <summary>
        /// Accumulates weekly hours.
        /// </summary>
        private static void AccumulateWeeklyHours(DateTime date, double duration, Dictionary<string, double> weeklyHoursDict, DayOfWeek weekStartDay)
        {
            var weekStart = GetWeekStartDate(date, weekStartDay);
            var weekEnd = weekStart.AddDays(6);
            var weekKey = $"{weekStart:yyyy-MM-dd}_{weekEnd:yyyy-MM-dd}";
            weeklyHoursDict.TryAdd(weekKey, 0);
            weeklyHoursDict[weekKey] += duration;
        }

        /// <summary>
        /// Materializes new schedule occurrences.
        /// </summary>
        private static List<DateTime> MaterializeNewSchedule(NewScheduleRequest request, DateTime extendedRangeStart, DateTime extendedRangeEnd)
        {
            return RecurrenceMaterializer.Materialize(request.StartDate, request.EndDate, request.RecurrenceRule)
                .Where(d => d >= extendedRangeStart && d <= extendedRangeEnd)
                .ToList();
        }

        /// <summary>
        /// Calculates shift duration, handling overnight.
        /// </summary>
        private static double CalculateShiftDuration(TimeSpan startTime, TimeSpan endTime)
        {
            var duration = (endTime - startTime).TotalHours;
            if (endTime < startTime)
            {
                duration = (TimeSpan.FromDays(1) - startTime + endTime).TotalHours;
            }
            return duration;
        }

        /// <summary>
        /// Builds weekly hours from daily hours.
        /// </summary>
        private static void BuildWeeklyFromDaily(Dictionary<DateTime, double> dailyHoursDict, Dictionary<string, double> weeklyHoursDict, DayOfWeek weekStartDay)
        {
            foreach (var dayEntry in dailyHoursDict)
            {
                var weekStart = GetWeekStartDate(dayEntry.Key, weekStartDay);
                var weekEnd = weekStart.AddDays(6);
                var weekKey = $"{weekStart:yyyy-MM-dd}_{weekEnd:yyyy-MM-dd}";
                weeklyHoursDict.TryAdd(weekKey, 0);
                weeklyHoursDict[weekKey] += dayEntry.Value;
            }
        }

        /// <summary>
        /// Adds new schedule hours to daily and weekly dictionaries.
        /// </summary>
        private static void AddNewScheduleToDictionaries(
            List<DateTime> occurrences,
            double newScheduleDuration,
            Dictionary<DateTime, double> dailyHoursDict,
            Dictionary<string, double> weeklyHoursDict,
            DayOfWeek weekStartDay,
            NewScheduleRequest request)
        {
            foreach (var occurrence in occurrences)
            {
                // Add to daily hours
                if (COUNT_OVERNIGHT_ON_CURRENT_DAY)
                {
                    dailyHoursDict.TryAdd(occurrence.Date, 0);
                    dailyHoursDict[occurrence.Date] += newScheduleDuration;
                }
                else
                {
                    if (request.EndTime < request.StartTime)
                    {
                        var startDateTime = occurrence.Date.Add(request.StartTime);
                        var midnightNextDay = occurrence.Date.AddDays(1);
                        var hoursOnCurrentDay = (midnightNextDay - startDateTime).TotalHours;
                        dailyHoursDict.TryAdd(occurrence.Date, 0);
                        dailyHoursDict[occurrence.Date] += hoursOnCurrentDay;
                        var nextDay = occurrence.Date.AddDays(1);
                        var hoursOnNextDay = newScheduleDuration - hoursOnCurrentDay;
                        dailyHoursDict.TryAdd(nextDay, 0);
                        dailyHoursDict[nextDay] += hoursOnNextDay;
                    }
                    else
                    {
                        dailyHoursDict.TryAdd(occurrence.Date, 0);
                        dailyHoursDict[occurrence.Date] += newScheduleDuration;
                    }
                }

                // Add to weekly hours
                var weekStart = GetWeekStartDate(occurrence.Date, weekStartDay);
                var weekEnd = weekStart.AddDays(6);
                var weekKey = $"{weekStart:yyyy-MM-dd}_{weekEnd:yyyy-MM-dd}";
                weeklyHoursDict.TryAdd(weekKey, 0);
                weeklyHoursDict[weekKey] += newScheduleDuration;
            }
        }

        /// <summary>
        /// Creates new schedule shifts with cumulative hours.
        /// </summary>
        private static List<MaterializedShift> CreateNewShifts(
            List<DateTime> occurrences,
            NewScheduleRequest request,
            double duration,
            Dictionary<DateTime, double> dailyHoursDict,
            Dictionary<string, double> weeklyHoursDict,
            DayOfWeek weekStartDay)
        {
            var newShifts = new List<MaterializedShift>();
            foreach (var occurrence in occurrences)
            {
                var weekStart = GetWeekStartDate(occurrence.Date, weekStartDay);
                var weekEnd = weekStart.AddDays(6);
                var weekKey = $"{weekStart:yyyy-MM-dd}_{weekEnd:yyyy-MM-dd}";
                double dayTotalHours = dailyHoursDict.GetValueOrDefault(occurrence.Date, 0);
                double weeklyTotalHours = weeklyHoursDict.GetValueOrDefault(weekKey, 0);

                newShifts.Add(new MaterializedShift
                {
                    Date = occurrence,
                    StartTime = request.StartTime,
                    EndTime = request.EndTime,
                    DurationHours = duration,
                    CumulativeDailyHours = dayTotalHours,
                    CumulativeWeeklyHours = weeklyTotalHours,
                    WeekStartDate = weekStart,
                    ScheduleId = request.ScheduleId,
                    PatternId = request.PatternId,
                    CaregiverId = request.CaregiverId,
                    CaregiverName = request.CaregiverName,
                    ClientName = request.ClientName,
                    ClientLocation = request.ClientLocation ?? "28.7041,77.1025", // Consistent default
                    IsNewSchedule = true
                });
            }
            return newShifts;
        }

        /// <summary>
        /// Calculates distance from previous shift using index.
        /// </summary>
        private static double CalculateDistanceFromPrevious(List<MaterializedShift> allShifts, int index, MaterializedShift currentShift, string caregiverHomeLocation)
        {
            if (string.IsNullOrEmpty(currentShift.ClientLocation))
                currentShift.ClientLocation = "28.7041,77.1025";

            if (index == 0)
                return CalculateDistance(caregiverHomeLocation, currentShift.ClientLocation);

            var previousShift = allShifts[index - 1];
            if (previousShift.Date.Date == currentShift.Date.Date)
                return CalculateDistance(previousShift.ClientLocation, currentShift.ClientLocation);

            return CalculateDistance(caregiverHomeLocation, currentShift.ClientLocation);
        }

        // =========================================================================
        // Console Output Helpers for Readability and Color
        // =========================================================================





        /// <summary>
        /// Prints summary and first 10 shifts.
        /// </summary>
        private static void PrintSummary(Stopwatch overallStopwatch, long initialMemory, Stopwatch step1, Stopwatch step2, Stopwatch step3, Stopwatch step4, Stopwatch step5, List<MaterializedShift> allShifts, List<ConflictResult> conflicts)
        {
            overallStopwatch.Stop();
            var finalMemory = GC.GetTotalMemory(false);
            var memoryUsed = Math.Max(0, finalMemory - initialMemory);

            Printer.PrintHeader("=== Materialization Summary ===", ConsoleColor.Magenta);
            Console.WriteLine($"Total execution time: {overallStopwatch.ElapsedMilliseconds}ms", ConsoleColor.Yellow);
            Console.WriteLine($"Memory used: {memoryUsed / 1024.0:F2} KB ({memoryUsed:N0} bytes)", ConsoleColor.Yellow);
            Console.WriteLine("Breakdown:", ConsoleColor.Gray);
            Console.WriteLine($" - STEP 1 (Calculate range): {step1.ElapsedMilliseconds}ms", ConsoleColor.Gray);
            Console.WriteLine($" - STEP 2 (Materialize existing): {step2.ElapsedMilliseconds}ms", ConsoleColor.Gray);
            Console.WriteLine($" - STEP 3 (Materialize new): {step3.ElapsedMilliseconds}ms", ConsoleColor.Gray);
            Console.WriteLine($" - STEP 4 (Sort all shifts): {step4.ElapsedMilliseconds}ms", ConsoleColor.Gray);
            Console.WriteLine($" - STEP 5 (Calculate & detect conflicts): {step5.ElapsedMilliseconds}ms", ConsoleColor.Gray);
            Console.WriteLine("Results:", ConsoleColor.Gray);
            Console.WriteLine($" - Total shifts: {allShifts.Count}", ConsoleColor.Gray);
            Console.WriteLine($" - Existing shifts: {allShifts.Count(s => !s.IsNewSchedule)}", ConsoleColor.Gray);
            Console.WriteLine($" - New shifts: {allShifts.Count(s => s.IsNewSchedule)}", ConsoleColor.Gray);
            Console.WriteLine($" - Conflicts detected: {conflicts.Count}", ConsoleColor.Red);
            if (allShifts.Any())
            {
                Console.WriteLine($" - Date range covered: {allShifts.Min(s => s.Date):yyyy-MM-dd} to {allShifts.Max(s => s.Date):yyyy-MM-dd}", ConsoleColor.Gray);
            }
            Console.WriteLine("==================================", ConsoleColor.Magenta);

            // Print first 10 shifts for verification
            Printer.PrintHeader("First 10 shifts (sorted by date and time):", ConsoleColor.Cyan);
            foreach (var shift in allShifts.Take(10))
            {
                var shiftType = shift.IsNewSchedule ? "[NEW]" : "[EXISTING]";
                var typeColor = shift.IsNewSchedule ? ConsoleColor.Green : ConsoleColor.Yellow;
                Console.ForegroundColor = typeColor;
                Console.Write(shiftType);
                Console.ResetColor();
                Console.WriteLine($" {shift.Date:yyyy-MM-dd} {shift.StartTime:hh\\:mm}-{shift.EndTime:hh\\:mm} " +
                                $"({shift.DurationHours:F1}h) - Caregiver: {shift.CaregiverName}, Schedule: {shift.ScheduleId}", ConsoleColor.White);
            }
        }

        // Existing helpers (unchanged for brevity)
        private static double CalculateDistance(string location1, string location2)
        {
            if (string.IsNullOrWhiteSpace(location1) || string.IsNullOrWhiteSpace(location2)) return 0;
            if (location1.Equals(location2, StringComparison.OrdinalIgnoreCase)) return 0;

            var parts1 = location1.Split(',');
            var parts2 = location2.Split(',');
            if (parts1.Length == 2 && parts2.Length == 2 &&
                double.TryParse(parts1[0].Trim(), out double lat1) &&
                double.TryParse(parts1[1].Trim(), out double lon1) &&
                double.TryParse(parts2[0].Trim(), out double lat2) &&
                double.TryParse(parts2[1].Trim(), out double lon2))
            {
                return CalculateHaversineDistance(lat1, lon1, lat2, lon2);
            }
            return 5.0; // Default small distance
        }

        private static double CalculateHaversineDistance(double lat1, double lon1, double lat2, double lon2)
        {
            const double R = 3958.8; // Earth radius in miles
            double dLat = ToRadians(lat2 - lat1);
            double dLon = ToRadians(lon2 - lon1);
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                      Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                      Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            double c = 2 * Math.Asin(Math.Sqrt(a));
            return R * c;
        }

        private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;

        private static HashSet<(int scheduleId, DateTime date)> LoadExcludedDates(NpgsqlConnection conn, DateTime rangeStart, DateTime rangeEnd)
        {
            var excludedDates = new HashSet<(int, DateTime)>();
            // Load exceptions
            try
            {
                string exceptionsSql = @"
                    SELECT schedule_id, occurrence_date
                    FROM schedule_exceptions
                    WHERE is_active = true
                      AND occurrence_date BETWEEN @start_date AND @end_date;";
                using (var cmd = new NpgsqlCommand(exceptionsSql, conn))
                {
                    cmd.Parameters.AddWithValue("@start_date", rangeStart);
                    cmd.Parameters.AddWithValue("@end_date", rangeEnd);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        excludedDates.Add((reader.GetInt32(0), reader.GetDateTime(1)));
                    }
                }
            }
            catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P01")
            {
                Printer.PrintWarning("schedule_exceptions table not found - skipping exception check");
            }

            // Load executions
            try
            {
                string executionSql = @"
                    SELECT schedule_id, shift_date
                    FROM shift_execution
                    WHERE status IN ('completed', 'no_show')
                      AND shift_date BETWEEN @start_date AND @end_date;";
                using (var cmd = new NpgsqlCommand(executionSql, conn))
                {
                    cmd.Parameters.AddWithValue("@start_date", rangeStart);
                    cmd.Parameters.AddWithValue("@end_date", rangeEnd);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        excludedDates.Add((reader.GetInt32(0), reader.GetDateTime(1)));
                    }
                }
            }
            catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P01")
            {
                Printer.PrintWarning("shift_execution table not found - skipping execution check");
            }
            return excludedDates;
        }

        private static DateTime GetWeekStartDate(DateTime date, DayOfWeek weekStartDay)
        {
            int daysFromWeekStart = ((int)date.DayOfWeek - (int)weekStartDay + 7) % 7;
            return date.AddDays(-daysFromWeekStart).Date;
        }

 
    }
}