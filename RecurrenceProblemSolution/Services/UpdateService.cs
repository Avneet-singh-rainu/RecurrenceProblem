using System;
using System.Collections.Generic;
using System.Linq;
using Npgsql;
using RecurrenceProblemSolution.Models;
using RecurrenceProblemSolution.Repository;

namespace RecurrenceProblemSolution.Services
{
    public static class UpdateService
    {
        public static void UpdateScheduleFlow(NpgsqlConnection conn)
        {
            Console.WriteLine("\n=== Update Schedule Pattern ===");

            // First, show available patterns (NOT schedules)
            ShowAvailablePatterns(conn);

            Console.Write("Enter pattern ID to update: ");
            int patternId = int.Parse(Console.ReadLine()!);

            // Get the pattern details
            var patternInfo = GetPatternInfo(conn, patternId);
            if (patternInfo == null)
            {
                Console.WriteLine($"❌ Pattern ID {patternId} not found.");
                return;
            }

            Console.WriteLine($"\n📋 Pattern Details:");
            Console.WriteLine($"   Schedule ID: {patternInfo.ScheduleId}");
            Console.WriteLine($"   Client: {patternInfo.ClientName}");
            Console.WriteLine($"   Caregiver: {patternInfo.CaregiverName}");
            Console.WriteLine($"   Period: {patternInfo.StartDate:yyyy-MM-dd} to {patternInfo.EndDate:yyyy-MM-dd}");
            Console.WriteLine($"   Time: {patternInfo.StartTime:hh\\:mm} - {patternInfo.EndTime:hh\\:mm}");
            Console.WriteLine($"   Recurrence: {patternInfo.RecurrenceRule}");

            Console.Write("\nEnter the occurrence date you want to update (yyyy-MM-dd): ");
            string? occurrenceDateInput = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(occurrenceDateInput))
            {
                Console.WriteLine("❌ Date cannot be empty.");
                return;
            }

            if (!DateTime.TryParse(occurrenceDateInput, out DateTime occurrenceDate))
            {
                Console.WriteLine("❌ Invalid date format. Please use yyyy-MM-dd format.");
                return;
            }

            Console.WriteLine("\nSelect update type:");
            Console.WriteLine("1. Update This Only (splits into 3 patterns, recurrence rule changes ignored)");
            Console.WriteLine("2. Update This and Forward (splits into 2 patterns, applies new recurrence rule)");
            Console.WriteLine("3. Update All Occurrences (applies new recurrence rule to entire pattern)");
            Console.Write("Enter choice (1-3): ");

            int updateType = int.Parse(Console.ReadLine()!);

            // Get new values
            Console.Write("Enter new start time (HH:mm) or press Enter to keep current: ");
            string? startTimeInput = Console.ReadLine();
            TimeSpan? newStartTime = string.IsNullOrWhiteSpace(startTimeInput) ? null : TimeSpan.Parse(startTimeInput);

            Console.Write("Enter new end time (HH:mm) or press Enter to keep current: ");
            string? endTimeInput = Console.ReadLine();
            TimeSpan? newEndTime = string.IsNullOrWhiteSpace(endTimeInput) ? null : TimeSpan.Parse(endTimeInput);

            Console.Write("Enter new caregiver name or press Enter to keep current: ");
            string? newCaregiverName = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(newCaregiverName)) newCaregiverName = null;

            Console.Write("Enter new service type or press Enter to keep current: ");
            string? newServiceType = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(newServiceType)) newServiceType = null;

            Console.Write("Enter new recurrence rule (e.g., '3 1 135') or press Enter to keep current: ");
            Console.WriteLine("  Format: 'interval frequency days' where:");
            Console.WriteLine("    interval: 1=daily, 2=weekly, 3=monthly");
            Console.WriteLine("    frequency: how often (1=every, 2=every other, etc.)");
            Console.WriteLine("    days: for weekly - 1234567 (Mon-Sun), for daily - 0");
            Console.Write("Your choice: ");
            string? newRecurrenceRule = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(newRecurrenceRule))
            {
                newRecurrenceRule = null;
            }
            else
            {
                // Basic validation of recurrence rule format
                var parts = newRecurrenceRule.Trim().Split(' ');
                if (parts.Length != 3 || !int.TryParse(parts[0], out _) || !int.TryParse(parts[1], out _))
                {
                    Console.WriteLine("⚠️ Warning: Recurrence rule format may be invalid. Expected format: 'interval frequency days'");
                    Console.Write("Continue anyway? (y/N): ");
                    var confirm = Console.ReadLine();
                    if (!string.Equals(confirm, "y", StringComparison.OrdinalIgnoreCase))
                    {
                        newRecurrenceRule = null;
                        Console.WriteLine("Keeping current recurrence rule.");
                    }
                }
            }

            // CONFLICT DETECTION PIPELINE
            Console.WriteLine("\n🔍 Running conflict detection...");

            // Determine effective date range based on update type
            DateTime checkStartDate, checkEndDate;
            switch (updateType)
            {
                case 1: // Update This Only
                    checkStartDate = occurrenceDate;
                    checkEndDate = occurrenceDate;
                    break;
                case 2: // Update This and Forward
                    checkStartDate = occurrenceDate;
                    checkEndDate = patternInfo.EndDate;
                    break;
                case 3: // Update All
                    checkStartDate = patternInfo.StartDate;
                    checkEndDate = patternInfo.EndDate;
                    break;
                default:
                    checkStartDate = patternInfo.StartDate;
                    checkEndDate = patternInfo.EndDate;
                    break;
            }

            // Get caregiver ID (use new caregiver if specified, otherwise existing)
            string caregiverToCheck = newCaregiverName ?? patternInfo.CaregiverName;
            int? checkCaregiverId = ScheduleRepository.GetCaregiverIdByName(conn, caregiverToCheck);

            if (!checkCaregiverId.HasValue)
            {
                Console.WriteLine($"❌ Caregiver '{caregiverToCheck}' not found in database");
                return;
            }

            // Determine new times and recurrence rule (use new if specified, otherwise existing)
            TimeSpan checkStartTime = newStartTime ?? patternInfo.StartTime;
            TimeSpan checkEndTime = newEndTime ?? patternInfo.EndTime;
            string checkRecurrenceRule = newRecurrenceRule ?? patternInfo.RecurrenceRule;

            // Fetch ALL patterns for this caregiver in the date range
            var patterns = ScheduleRepository.FetchPatternsWithThreshold(
                conn,
                checkStartDate,
                checkEndDate,
                excludeScheduleId: null,
                filterCaregiverId: checkCaregiverId.Value
            );

            Console.WriteLine($"   📦 Fetched {patterns.Count} existing patterns for caregiver");

            // CRITICAL: Split the pattern being updated based on update type
            // This simulates the final state BEFORE database changes
            patterns = SplitPatternBeforeConflictDetection(
                patterns,
                updateType,
                occurrenceDate,
                patternId,
                checkStartTime,
                checkEndTime,
                checkRecurrenceRule,
                checkCaregiverId.Value,
                caregiverToCheck
            );

            Console.WriteLine($"   ✂️  After virtual split: {patterns.Count} patterns (for conflict detection)");




            // Fetch caregiver data for the single caregiver
            var caregiverData = ScheduleRepository.FetchSingleCaregiverData(conn, checkCaregiverId.Value);

            if (caregiverData == null)
            {
                Console.WriteLine($"❌ Could not fetch data for caregiver ID: {checkCaregiverId.Value}");
                return;
            }

            // Create a NewScheduleRequest object for conflict detection
            var newTaskRequest = new NewScheduleRequest
            {
                StartDate = checkStartDate,
                EndDate = checkEndDate,
                StartTime = checkStartTime,
                EndTime = checkEndTime,
                CaregiverName = caregiverToCheck,
                RecurrenceRule = checkRecurrenceRule
            };

            // Use unified conflict detection - single-pass optimization
            var (shifts, conflicts,usageSummary) = ConflictDetectionService.MaterializeAndDetectConflicts(
                conn,
                patterns,
                checkStartDate,
                checkEndDate,
                caregiverData,
                newTaskRequest
            );

            if (conflicts.Any())
            {
                Console.WriteLine($"\n⚠️  Found {conflicts.Count} conflict(s):");
                Console.WriteLine(new string('=', 60));

                for (int i = 0; i < conflicts.Count; i++)
                {
                    var conflict = conflicts[i];
                    Console.WriteLine($"{i + 1}. [{conflict.Severity}] {conflict.Type}");
                    Console.WriteLine($"   {conflict.Description}");
                    if (conflict.AffectedDate.HasValue)
                    {
                        Console.WriteLine($"   Affected Date: {conflict.AffectedDate.Value:yyyy-MM-dd}");
                    }
                    Console.WriteLine();
                }

                Console.WriteLine(new string('=', 60));
                Console.Write("Do you want to proceed with the update despite conflicts? (y/N): ");
                string? response = Console.ReadLine();

                if (!string.Equals(response, "y", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(response, "yes", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("❌ Update cancelled due to conflicts.");
                    return;
                }

                Console.WriteLine("⚠️  Proceeding with update despite conflicts...");
            }
            else
            {
                Console.WriteLine("✅ No conflicts detected. Proceeding with update...");
            }

            using var tran = conn.BeginTransaction();
            try
            {
                switch (updateType)
                {
                    case 1:
                        UpdatePatternThisOnly(conn, tran, patternId, patternInfo, occurrenceDate, 
                            newStartTime, newEndTime, newCaregiverName, newServiceType);
                        break;
                    case 2:
                        UpdatePatternThisAndForward(conn, tran, patternId, patternInfo, occurrenceDate, 
                            newStartTime, newEndTime, newCaregiverName, newServiceType, newRecurrenceRule);
                        break;
                    case 3:
                        UpdatePatternAll(conn, tran, patternId, patternInfo,
                            newStartTime, newEndTime, newCaregiverName, newServiceType, newRecurrenceRule);
                        break;
                    default:
                        Console.WriteLine("❌ Invalid choice.");
                        return;
                }

                tran.Commit();
                Console.WriteLine("✅ Pattern updated successfully!");

                // Show summary if there were conflicts
                if (conflicts.Any())
                {
                    Console.WriteLine($"\n📋 Update completed with {conflicts.Count} acknowledged conflict(s).");
                }
            }
            catch (Exception ex)
            {
                tran.Rollback();
                Console.WriteLine($"❌ Error updating pattern: {ex.Message}");
                Console.WriteLine($"   Details: {ex.StackTrace}");
            }
        }

        // ============================================================================
        // HELPER METHODS - Pattern-based Operations
        // ============================================================================

        private static void ShowAvailablePatterns(NpgsqlConnection conn)
        {
            Console.WriteLine("\n=== Available Patterns ===");
            string sql = @"
                SELECT sp.pattern_id, sp.schedule_id, c.client_name, cg.caregiver_name, 
                       sp.start_date, sp.end_date, sp.start_time, sp.end_time, sp.recurrence_rule
                FROM schedule_pattern sp
                JOIN schedule s ON sp.schedule_id = s.schedule_id
                JOIN client c ON s.client_id = c.client_id
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE sp.is_active = true
                ORDER BY sp.pattern_id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                Console.WriteLine($"Pattern ID: {reader.GetInt32(0)} | Schedule ID: {reader.GetInt32(1)} | " +
                                $"Client: {reader.GetString(2)} | Caregiver: {reader.GetString(3)} | " +
                                $"Period: {reader.GetDateTime(4):yyyy-MM-dd} to {reader.GetDateTime(5):yyyy-MM-dd} | " +
                                $"Time: {reader.GetTimeSpan(6):hh\\:mm}-{reader.GetTimeSpan(7):hh\\:mm} | " +
                                $"Rule: {reader.GetString(8)}");
            }
            Console.WriteLine();
        }

        private static PatternInfo? GetPatternInfo(NpgsqlConnection conn, int patternId)
        {
            string sql = @"
                SELECT sp.pattern_id, sp.schedule_id, c.client_name, cg.caregiver_name, cg.caregiver_id,
                       sp.start_date, sp.end_date, sp.start_time, sp.end_time, 
                       sp.recurrence_rule, sp.service_type
                FROM schedule_pattern sp
                JOIN schedule s ON sp.schedule_id = s.schedule_id
                JOIN client c ON s.client_id = c.client_id
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE sp.pattern_id = @pattern_id AND sp.is_active = true;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@pattern_id", patternId);
            using var reader = cmd.ExecuteReader();

            if (reader.Read())
            {
                return new PatternInfo
                {
                    PatternId = reader.GetInt32(0),
                    ScheduleId = reader.GetInt32(1),
                    ClientName = reader.GetString(2),
                    CaregiverName = reader.GetString(3),
                    CaregiverId = reader.GetInt32(4),
                    StartDate = reader.GetDateTime(5),
                    EndDate = reader.GetDateTime(6),
                    StartTime = reader.GetTimeSpan(7),
                    EndTime = reader.GetTimeSpan(8),
                    RecurrenceRule = reader.GetString(9),
                    ServiceType = reader.IsDBNull(10) ? null : reader.GetString(10)
                };
            }

            return null;
        }

        private static List<PatternData> SplitPatternBeforeConflictDetection(
            List<PatternData> patterns,
            int updateType,
            DateTime occurrenceDate,
            int patternIdToUpdate,
            TimeSpan newStartTime,
            TimeSpan newEndTime,
            string newRecurrenceRule,
            int newCaregiverId,
            string newCaregiverName)
        {
            var result = new List<PatternData>();

            // Get the schedule_id from the pattern being updated
            int? scheduleIdBeingUpdated = patterns.FirstOrDefault(p => p.PatternId == patternIdToUpdate)?.ScheduleId;

            foreach (var p in patterns)
            {
                // For "Update This And Forward", we need to handle ALL patterns in the same schedule
                bool isInSameSchedule = (scheduleIdBeingUpdated.HasValue && p.ScheduleId == scheduleIdBeingUpdated.Value);
                bool isThePatternBeingUpdated = (p.PatternId == patternIdToUpdate);

                // For Update Type 2 (This And Forward): Exclude ALL patterns in the schedule that are >= occurrenceDate
                if (updateType == 2 && isInSameSchedule)
                {
                    // If pattern ends BEFORE occurrence date → keep it entirely
                    if (p.EndDate < occurrenceDate)
                    {
                        result.Add(p);
                        continue;
                    }
                    // If pattern SPANS occurrence date → keep only the "before" part
                    else if (p.StartDate < occurrenceDate && p.EndDate >= occurrenceDate)
                    {
                        DateTime before = occurrenceDate.AddDays(-1);
                        result.Add(new PatternData
                        {
                            PatternId = p.PatternId,
                            ScheduleId = p.ScheduleId,
                            StartDate = p.StartDate,
                            EndDate = before,
                            StartTime = p.StartTime,
                            EndTime = p.EndTime,
                            CaregiverId = p.CaregiverId,
                            CaregiverName = p.CaregiverName,
                            RecurrenceRule = p.RecurrenceRule,
                            ServiceType = p.ServiceType
                        });
                        continue;
                    }
                    // If pattern starts ON OR AFTER occurrence date → EXCLUDE it (don't add)
                    else if (p.StartDate >= occurrenceDate)
                    {
                        // Exclude this pattern - it will have new settings
                        continue;
                    }
                }

                // For other update types, only handle the specific pattern being updated
                if (!isThePatternBeingUpdated)
                {
                    result.Add(p);
                    continue;
                }

                // This is the pattern being updated - split it based on updateType
                bool coversDay = p.StartDate <= occurrenceDate && p.EndDate >= occurrenceDate;

                switch (updateType)
                {
                    case 1: // Update This Only — ONLY keep "before" and "after" parts (EXCLUDE the updated day)
                        if (!coversDay)
                        {
                            result.Add(p);
                            break;
                        }

                        DateTime before = occurrenceDate.AddDays(-1);
                        DateTime after = occurrenceDate.AddDays(1);

                        // Part 1: before (original settings) - KEEP for conflict detection
                        if (p.StartDate < occurrenceDate)
                        {
                            result.Add(new PatternData
                            {
                                PatternId = p.PatternId,
                                ScheduleId = p.ScheduleId,
                                StartDate = p.StartDate,
                                EndDate = before,
                                StartTime = p.StartTime,
                                EndTime = p.EndTime,
                                CaregiverId = p.CaregiverId,
                                CaregiverName = p.CaregiverName,
                                RecurrenceRule = p.RecurrenceRule,
                                ServiceType = p.ServiceType
                            });
                        }

                        // Part 2: selected day (NEW settings) - EXCLUDE (don't add it)
                        // This is the day being updated, so we don't check conflicts against it

                        // Part 3: after (original settings) - KEEP for conflict detection
                        if (p.EndDate > occurrenceDate)
                        {
                            result.Add(new PatternData
                            {
                                PatternId = p.PatternId,
                                ScheduleId = p.ScheduleId,
                                StartDate = after,
                                EndDate = p.EndDate,
                                StartTime = p.StartTime,
                                EndTime = p.EndTime,
                                CaregiverId = p.CaregiverId,
                                CaregiverName = p.CaregiverName,
                                RecurrenceRule = p.RecurrenceRule,
                                ServiceType = p.ServiceType
                            });
                        }
                        break;

                    case 2: // Update This And Forward — Already handled above for ALL patterns in schedule
                        // This case shouldn't be reached because we handle it earlier
                        // But just in case, don't add anything
                        break;

                    case 3: // Update All — EXCLUDE entire pattern (don't add it)
                        // The entire pattern is being updated with new settings,
                        // so we don't check conflicts against it
                        break;

                    default:
                        result.Add(p);
                        break;
                }
            }

            return result;
        }

        // ============================================================================
        // DATABASE UPDATE METHODS - Pattern-based Operations
        // ============================================================================

        private static void UpdatePatternThisOnly(NpgsqlConnection conn, NpgsqlTransaction tran, 
            int patternId, PatternInfo currentPattern, DateTime occurrenceDate,
            TimeSpan? newStartTime, TimeSpan? newEndTime, string? newCaregiverName, string? newServiceType)
        {
            Console.WriteLine($"🔄 Updating pattern {patternId} - This Only mode");

            DateTime dayBefore = occurrenceDate.AddDays(-1);
            DateTime dayAfter = occurrenceDate.AddDays(1);

            // Delete the original pattern completely
            string deleteSql = "DELETE FROM schedule_pattern WHERE pattern_id = @pattern_id";
            using (var cmd = new NpgsqlCommand(deleteSql, conn, tran))
            {
                cmd.Parameters.AddWithValue("@pattern_id", patternId);
                int rowsDeleted = cmd.ExecuteNonQuery();
                Console.WriteLine($"   ✅ Deleted original pattern {patternId} ({rowsDeleted} row(s))");
            }

            // Create 3 new patterns under the SAME schedule_id
            int newPatternsCreated = 0;

            // Pattern 1: Before (if applicable)
            if (currentPattern.StartDate < occurrenceDate)
            {
                ScheduleRepository.InsertSchedulePattern(conn, tran, currentPattern.ScheduleId,
                    currentPattern.StartDate, dayBefore,
                    currentPattern.StartTime, currentPattern.EndTime,
                    currentPattern.CaregiverId, currentPattern.ServiceType, currentPattern.RecurrenceRule);
                newPatternsCreated++;
                Console.WriteLine($"   ✅ Created BEFORE pattern: {currentPattern.StartDate:yyyy-MM-dd} to {dayBefore:yyyy-MM-dd}");
            }

            // Pattern 2: Single occurrence (with new settings)
            int? newCaregiverId = string.IsNullOrWhiteSpace(newCaregiverName)
                ? currentPattern.CaregiverId
                : ScheduleRepository.GetCaregiverIdByName(conn, newCaregiverName);

            if (newCaregiverId.HasValue)
            {
                ScheduleRepository.InsertSchedulePattern(conn, tran, currentPattern.ScheduleId,
                    occurrenceDate, occurrenceDate,
                    newStartTime ?? currentPattern.StartTime,
                    newEndTime ?? currentPattern.EndTime,
                    newCaregiverId.Value,
                    newServiceType ?? currentPattern.ServiceType,
                    "1 1"); // Single occurrence
                newPatternsCreated++;
                Console.WriteLine($"   ✅ Created SINGLE occurrence pattern: {occurrenceDate:yyyy-MM-dd}");
            }

            // Pattern 3: After (if applicable)
            if (currentPattern.EndDate > occurrenceDate)
            {
                ScheduleRepository.InsertSchedulePattern(conn, tran, currentPattern.ScheduleId,
                    dayAfter, currentPattern.EndDate,
                    currentPattern.StartTime, currentPattern.EndTime,
                    currentPattern.CaregiverId, currentPattern.ServiceType, currentPattern.RecurrenceRule);
                newPatternsCreated++;
                Console.WriteLine($"   ✅ Created AFTER pattern: {dayAfter:yyyy-MM-dd} to {currentPattern.EndDate:yyyy-MM-dd}");
            }

            Console.WriteLine($"   ✅ Total: Created {newPatternsCreated} new pattern(s) for schedule {currentPattern.ScheduleId}");
        }

        private static void UpdatePatternThisAndForward(NpgsqlConnection conn, NpgsqlTransaction tran,
            int patternId, PatternInfo currentPattern, DateTime occurrenceDate,
            TimeSpan? newStartTime, TimeSpan? newEndTime, string? newCaregiverName, string? newServiceType, string? newRecurrenceRule)
        {
            Console.WriteLine($"🔄 Updating schedule {currentPattern.ScheduleId} - This And Forward mode (from {occurrenceDate:yyyy-MM-dd})");

            DateTime dayBefore = occurrenceDate.AddDays(-1);

            // STEP 1: Get ALL patterns in this schedule
            string fetchSql = @"
                SELECT pattern_id, start_date, end_date, start_time, end_time, 
                       caregiver_id, service_type, recurrence_rule
                FROM schedule_pattern
                WHERE schedule_id = @schedule_id AND is_active = true
                ORDER BY start_date, pattern_id";

            var allPatternsInSchedule = new List<(int patternId, DateTime startDate, DateTime endDate, 
                TimeSpan startTime, TimeSpan endTime, int caregiverId, string? serviceType, string recurrenceRule)>();

            using (var cmd = new NpgsqlCommand(fetchSql, conn, tran))
            {
                cmd.Parameters.AddWithValue("@schedule_id", currentPattern.ScheduleId);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    allPatternsInSchedule.Add((
                        reader.GetInt32(0),
                        reader.GetDateTime(1),
                        reader.GetDateTime(2),
                        reader.GetTimeSpan(3),
                        reader.GetTimeSpan(4),
                        reader.GetInt32(5),
                        reader.IsDBNull(6) ? null : reader.GetString(6),
                        reader.GetString(7)
                    ));
                }
            }

            Console.WriteLine($"   📦 Found {allPatternsInSchedule.Count} pattern(s) in schedule {currentPattern.ScheduleId}");

            // STEP 2: Delete ALL patterns in this schedule
            string deleteAllSql = "DELETE FROM schedule_pattern WHERE schedule_id = @schedule_id";
            using (var cmd = new NpgsqlCommand(deleteAllSql, conn, tran))
            {
                cmd.Parameters.AddWithValue("@schedule_id", currentPattern.ScheduleId);
                int rowsDeleted = cmd.ExecuteNonQuery();
                Console.WriteLine($"   🗑️  Deleted {rowsDeleted} pattern(s) from schedule {currentPattern.ScheduleId}");
            }

            // STEP 3: Recreate patterns - Combine all forward parts into ONE pattern
            int newPatternsCreated = 0;
            int? newCaregiverId = string.IsNullOrWhiteSpace(newCaregiverName)
                ? (int?)null
                : ScheduleRepository.GetCaregiverIdByName(conn, newCaregiverName);

            // Track the combined forward pattern range
            DateTime? forwardStartDate = null;
            DateTime? forwardEndDate = null;

            // First pass: Keep "before" patterns and determine forward range
            foreach (var pattern in allPatternsInSchedule)
            {
                // If pattern ends BEFORE occurrence date → keep it as-is (OLD settings)
                if (pattern.endDate < occurrenceDate)
                {
                    ScheduleRepository.InsertSchedulePattern(conn, tran, currentPattern.ScheduleId,
                        pattern.startDate, pattern.endDate,
                        pattern.startTime, pattern.endTime,
                        pattern.caregiverId, pattern.serviceType, pattern.recurrenceRule);
                    newPatternsCreated++;
                    Console.WriteLine($"   ✅ Kept pattern (before occurrence): {pattern.startDate:yyyy-MM-dd} to {pattern.endDate:yyyy-MM-dd}");
                }
                // If pattern SPANS occurrence date → keep "before" part and track forward range
                else if (pattern.startDate < occurrenceDate && pattern.endDate >= occurrenceDate)
                {
                    // Part 1: Before occurrence (OLD settings)
                    ScheduleRepository.InsertSchedulePattern(conn, tran, currentPattern.ScheduleId,
                        pattern.startDate, dayBefore,
                        pattern.startTime, pattern.endTime,
                        pattern.caregiverId, pattern.serviceType, pattern.recurrenceRule);
                    newPatternsCreated++;
                    Console.WriteLine($"   ✅ Created BEFORE part: {pattern.startDate:yyyy-MM-dd} to {dayBefore:yyyy-MM-dd} (old settings)");

                    // Track forward range
                    if (!forwardStartDate.HasValue || occurrenceDate < forwardStartDate.Value)
                        forwardStartDate = occurrenceDate;
                    if (!forwardEndDate.HasValue || pattern.endDate > forwardEndDate.Value)
                        forwardEndDate = pattern.endDate;
                }
                // If pattern starts ON OR AFTER occurrence date → track for combined forward pattern
                else if (pattern.startDate >= occurrenceDate)
                {
                    if (!forwardStartDate.HasValue || pattern.startDate < forwardStartDate.Value)
                        forwardStartDate = pattern.startDate;
                    if (!forwardEndDate.HasValue || pattern.endDate > forwardEndDate.Value)
                        forwardEndDate = pattern.endDate;
                }
            }

            // Create ONE combined forward pattern with NEW settings
            if (forwardStartDate.HasValue && forwardEndDate.HasValue)
            {
                ScheduleRepository.InsertSchedulePattern(conn, tran, currentPattern.ScheduleId,
                    forwardStartDate.Value, forwardEndDate.Value,
                    newStartTime ?? currentPattern.StartTime,
                    newEndTime ?? currentPattern.EndTime,
                    newCaregiverId ?? currentPattern.CaregiverId,
                    newServiceType ?? currentPattern.ServiceType,
                    newRecurrenceRule ?? currentPattern.RecurrenceRule);
                newPatternsCreated++;
                Console.WriteLine($"   ✅ Created COMBINED FORWARD pattern: {forwardStartDate.Value:yyyy-MM-dd} to {forwardEndDate.Value:yyyy-MM-dd} (NEW settings)");
            }

            Console.WriteLine($"   ✅ Total: Created {newPatternsCreated} new pattern(s) for schedule {currentPattern.ScheduleId}");
        }

        private static void UpdatePatternAll(NpgsqlConnection conn, NpgsqlTransaction tran,
            int patternId, PatternInfo currentPattern,
            TimeSpan? newStartTime, TimeSpan? newEndTime, string? newCaregiverName, string? newServiceType, string? newRecurrenceRule)
        {
            Console.WriteLine($"🔄 Updating pattern {patternId} - Update All mode");

            // Get new caregiver ID if specified
            int? newCaregiverId = string.IsNullOrWhiteSpace(newCaregiverName)
                ? (int?)null
                : ScheduleRepository.GetCaregiverIdByName(conn, newCaregiverName);

            // Build dynamic UPDATE SQL based on what fields are being changed
            var updates = new List<string>();
            var parameters = new List<(string name, object value)>();

            if (newStartTime.HasValue)
            {
                updates.Add("start_time = @start_time");
                parameters.Add(("@start_time", newStartTime.Value));
            }

            if (newEndTime.HasValue)
            {
                updates.Add("end_time = @end_time");
                parameters.Add(("@end_time", newEndTime.Value));
            }

            if (newCaregiverId.HasValue)
            {
                updates.Add("caregiver_id = @caregiver_id");
                parameters.Add(("@caregiver_id", newCaregiverId.Value));
            }

            if (!string.IsNullOrWhiteSpace(newServiceType))
            {
                updates.Add("service_type = @service_type");
                parameters.Add(("@service_type", newServiceType!));
            }

            if (!string.IsNullOrWhiteSpace(newRecurrenceRule))
            {
                updates.Add("recurrence_rule = @recurrence_rule");
                parameters.Add(("@recurrence_rule", newRecurrenceRule!));
            }

            if (updates.Count == 0)
            {
                Console.WriteLine("   ⚠️  No changes specified - nothing to update");
                return;
            }

            string updateSql = $"UPDATE schedule_pattern SET {string.Join(", ", updates)} WHERE pattern_id = @pattern_id";

            using (var cmd = new NpgsqlCommand(updateSql, conn, tran))
            {
                cmd.Parameters.AddWithValue("@pattern_id", patternId);
                foreach (var (name, value) in parameters)
                {
                    cmd.Parameters.AddWithValue(name, value);
                }

                int rowsAffected = cmd.ExecuteNonQuery();
                Console.WriteLine($"   ✅ Updated pattern {patternId} ({rowsAffected} row(s) affected)");
            }
        }

        // ============================================================================
        // OLD HELPER METHODS (Keep for backward compatibility or remove if not needed)
        // ============================================================================

        private static void ShowAvailableSchedules(NpgsqlConnection conn)
        {
            Console.WriteLine("\n=== Available Schedules ===");
            string sql = @"
                SELECT s.schedule_id, c.client_name, cg.caregiver_name, s.start_date, s.end_date, sp.recurrence_rule
                FROM schedule s
                JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
                JOIN client c ON s.client_id = c.client_id
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                ORDER BY s.schedule_id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                Console.WriteLine($"ID: {reader.GetInt32(reader.GetOrdinal("schedule_id"))} | " +
                                $"Client: {reader.GetString(reader.GetOrdinal("client_name"))} | " +
                                $"Caregiver: {reader.GetString(reader.GetOrdinal("caregiver_name"))} | " +
                                $"Period: {reader.GetDateTime(reader.GetOrdinal("start_date")):yyyy-MM-dd} to {reader.GetDateTime(reader.GetOrdinal("end_date")):yyyy-MM-dd} | " +
                                $"Rule: {reader.GetString(reader.GetOrdinal("recurrence_rule"))}");
            }
            Console.WriteLine();
        }

        private static void ShowScheduleDetails(NpgsqlConnection conn, int scheduleId)
        {
            // This method is referenced but implementation should be in ViewService or kept here
            Console.WriteLine($"\n=== Schedule {scheduleId} Details ===");
            // Simplified version - full implementation can be added if needed
        }

        private static void UpdateThisOnly(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId, DateTime occurrenceDate,
            TimeSpan? newStartTime, TimeSpan? newEndTime, string? newCaregiverName, string? newServiceType, string? newRecurrenceRule)
        {
            // Get current schedule pattern
            var currentPattern = ScheduleRepository.GetSchedulePattern(conn, tran, scheduleId);
            if (currentPattern == null)
            {
                throw new Exception("Schedule pattern not found");
            }

            // Calculate dates for the three patterns
            DateTime dayBefore = occurrenceDate.AddDays(-1);
            DateTime dayAfter = occurrenceDate.AddDays(1);

            // Update schedule dates and delete old patterns
            ScheduleRepository.UpdateScheduleDates(conn, tran, scheduleId, currentPattern.StartDate, currentPattern.EndDate);
            ScheduleRepository.DeleteSchedulePatterns(conn, tran, scheduleId);

            // Now create the new patterns
            if (currentPattern.StartDate < occurrenceDate)
            {
                var caregiverId = ScheduleRepository.GetCaregiverIdByName(conn, currentPattern.CaregiverName);
                if (caregiverId.HasValue)
                {
                    ScheduleRepository.InsertSchedulePattern(conn, tran, scheduleId, currentPattern.StartDate, dayBefore,
                        currentPattern.StartTime, currentPattern.EndTime, caregiverId.Value,
                        currentPattern.ServiceType, currentPattern.RecurrenceRule);
                }
            }

            // Single occurrence pattern - always use "1 1" for single occurrence
            var newCaregiverId = ScheduleRepository.GetCaregiverIdByName(conn, newCaregiverName ?? currentPattern.CaregiverName);
            if (newCaregiverId.HasValue)
            {
                ScheduleRepository.InsertSchedulePattern(conn, tran, scheduleId, occurrenceDate, occurrenceDate,
                    newStartTime ?? currentPattern.StartTime,
                    newEndTime ?? currentPattern.EndTime,
                    newCaregiverId.Value,
                    newServiceType ?? currentPattern.ServiceType,
                    "1 1"); // Always single occurrence for "Update This Only"
            }

            if (currentPattern.EndDate > occurrenceDate)
            {
                var caregiverId = ScheduleRepository.GetCaregiverIdByName(conn, currentPattern.CaregiverName);
                if (caregiverId.HasValue)
                {
                    ScheduleRepository.InsertSchedulePattern(conn, tran, scheduleId, dayAfter, currentPattern.EndDate,
                        currentPattern.StartTime, currentPattern.EndTime, caregiverId.Value,
                        currentPattern.ServiceType, currentPattern.RecurrenceRule);
                }
            }
        }

        private static void UpdateThisAndForward(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId, DateTime occurrenceDate,
            TimeSpan? newStartTime, TimeSpan? newEndTime, string? newCaregiverName, string? newServiceType, string? newRecurrenceRule)
        {
            // Get current schedule pattern
            var currentPattern = ScheduleRepository.GetSchedulePattern(conn, tran, scheduleId);
            if (currentPattern == null)
            {
                throw new Exception("Schedule pattern not found");
            }

            DateTime dayBefore = occurrenceDate.AddDays(-1);

            // Update schedule dates and delete old patterns
            ScheduleRepository.UpdateScheduleDates(conn, tran, scheduleId, currentPattern.StartDate, currentPattern.EndDate);
            ScheduleRepository.DeleteSchedulePatterns(conn, tran, scheduleId);

            // Pattern 1: Original pattern until day BEFORE occurrence (if applicable)
            if (currentPattern.StartDate < occurrenceDate)
            {
                var caregiverId = ScheduleRepository.GetCaregiverIdByName(conn, currentPattern.CaregiverName);
                if (caregiverId.HasValue)
                {
                    ScheduleRepository.InsertSchedulePattern(conn, tran, scheduleId, currentPattern.StartDate, dayBefore,
                        currentPattern.StartTime, currentPattern.EndTime, caregiverId.Value,
                        currentPattern.ServiceType, currentPattern.RecurrenceRule);
                }
            }

            // Pattern 2: New pattern FROM the selected occurrence date forward (inclusive)
            var newCaregiverId = ScheduleRepository.GetCaregiverIdByName(conn, newCaregiverName ?? currentPattern.CaregiverName);
            if (newCaregiverId.HasValue)
            {
                ScheduleRepository.InsertSchedulePattern(conn, tran, scheduleId, occurrenceDate, currentPattern.EndDate,
                    newStartTime ?? currentPattern.StartTime,
                    newEndTime ?? currentPattern.EndTime,
                    newCaregiverId.Value,
                    newServiceType ?? currentPattern.ServiceType,
                    newRecurrenceRule ?? currentPattern.RecurrenceRule);
            }
        }

        private static void UpdateAllOccurrences(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId,
            TimeSpan? newStartTime, TimeSpan? newEndTime, string? newCaregiverName, string? newServiceType, string? newRecurrenceRule)
        {
            // Get current schedule pattern to preserve unchanged values
            var currentPattern = ScheduleRepository.GetSchedulePattern(conn, tran, scheduleId);
            if (currentPattern == null)
            {
                throw new Exception("Schedule not found");
            }

            Console.WriteLine("🔄 Updating all occurrences - replacing all patterns with single unified pattern...");

            // Delete ALL existing patterns for this schedule
            ScheduleRepository.DeleteSchedulePatterns(conn, tran, scheduleId);
            Console.WriteLine($"   ✅ Deleted existing pattern(s)");

            // Get caregiver ID for the new caregiver (or keep existing)
            string finalCaregiverName = newCaregiverName ?? currentPattern.CaregiverName;
            int? caregiverId = ScheduleRepository.GetCaregiverIdByName(conn, finalCaregiverName);
            if (!caregiverId.HasValue)
            {
                throw new Exception($"Caregiver '{finalCaregiverName}' not found in database");
            }

            // Create ONE new pattern with all the updated settings
            ScheduleRepository.InsertSchedulePattern(conn, tran, scheduleId,
                currentPattern.StartDate, currentPattern.EndDate,
                newStartTime ?? currentPattern.StartTime,
                newEndTime ?? currentPattern.EndTime,
                caregiverId.Value,
                newServiceType ?? currentPattern.ServiceType,
                newRecurrenceRule ?? currentPattern.RecurrenceRule);

            Console.WriteLine("   ✅ Created new unified pattern for entire schedule");
            Console.WriteLine("✅ Update All Occurrences completed - schedule now has single pattern");
        }
    }
}
