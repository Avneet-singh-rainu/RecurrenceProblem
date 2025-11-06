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
            Console.WriteLine("\n=== Update Schedule ===");

            // First, show available schedules
            ShowAvailableSchedules(conn);

            Console.Write("Enter schedule ID to update: ");
            int scheduleId = int.Parse(Console.ReadLine()!);

            // Show current schedule details and materialized occurrences
            ShowScheduleDetails(conn, scheduleId);

            Console.Write("Enter the occurrence date you want to update (yyyy-MM-dd): ");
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
            Console.WriteLine("3. Update All Occurrences (applies new recurrence rule to entire schedule)");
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

            // Get schedule info to determine date range for conflict checking
            var scheduleInfo = GetScheduleInfoForConflictCheck(conn, scheduleId);
            if (scheduleInfo == null)
            {
                Console.WriteLine("❌ Could not retrieve schedule information");
                return;
            }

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
                    checkEndDate = scheduleInfo.EndDate;
                    break;
                case 3: // Update All
                    checkStartDate = scheduleInfo.StartDate;
                    checkEndDate = scheduleInfo.EndDate;
                    break;
                default:
                    checkStartDate = scheduleInfo.StartDate;
                    checkEndDate = scheduleInfo.EndDate;
                    break;
            }

            // Get caregiver ID (use new caregiver if specified, otherwise existing)
            string caregiverToCheck = newCaregiverName ?? scheduleInfo.CaregiverName;
            int? checkCaregiverId = ScheduleRepository.GetCaregiverIdByName(conn, caregiverToCheck);

            if (!checkCaregiverId.HasValue)
            {
                Console.WriteLine($"❌ Caregiver '{caregiverToCheck}' not found in database");
                return;
            }

            // Determine new times and recurrence rule (use new if specified, otherwise existing)
            TimeSpan checkStartTime = newStartTime ?? scheduleInfo.StartTime;
            TimeSpan checkEndTime = newEndTime ?? scheduleInfo.EndTime;
            string checkRecurrenceRule = newRecurrenceRule ?? scheduleInfo.RecurrenceRule;

            // Fetch patterns excluding the schedule being updated
            var patterns = ScheduleRepository.FetchPatternsWithThreshold(
                conn,
                checkStartDate,
                checkEndDate,
                excludeScheduleId: scheduleId,
                filterCaregiverId: checkCaregiverId.Value
            );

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
            var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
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
                        UpdateThisOnly(conn, tran, scheduleId, occurrenceDate, newStartTime, newEndTime, newCaregiverName, newServiceType, newRecurrenceRule);
                        break;
                    case 2:
                        UpdateThisAndForward(conn, tran, scheduleId, occurrenceDate, newStartTime, newEndTime, newCaregiverName, newServiceType, newRecurrenceRule);
                        break;
                    case 3:
                        UpdateAllOccurrences(conn, tran, scheduleId, newStartTime, newEndTime, newCaregiverName, newServiceType, newRecurrenceRule);
                        break;
                    default:
                        Console.WriteLine("❌ Invalid choice.");
                        return;
                }

                tran.Commit();
                Console.WriteLine("✅ Schedule updated successfully!");

                // Show summary if there were conflicts
                if (conflicts.Any())
                {
                    Console.WriteLine($"\n📋 Update completed with {conflicts.Count} acknowledged conflict(s).");
                }
            }
            catch (Exception ex)
            {
                tran.Rollback();
                Console.WriteLine($"❌ Error updating schedule: {ex.Message}");
            }
        }

        // Helper methods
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

        private static ScheduleInfo? GetScheduleInfoForConflictCheck(NpgsqlConnection conn, int scheduleId)
        {
            string sql = @"
                SELECT s.schedule_id, c.client_name, cg.caregiver_name, 
                       s.start_date, s.end_date, sp.start_time, sp.end_time, 
                       sp.recurrence_rule, sp.service_type
                FROM schedule s
                JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
                JOIN client c ON s.client_id = c.client_id
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE s.schedule_id = @id
                LIMIT 1;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", scheduleId);
            using var reader = cmd.ExecuteReader();

            if (reader.Read())
            {
                return new ScheduleInfo
                {
                    ScheduleId = reader.GetInt32(0),
                    ClientName = reader.GetString(1),
                    CaregiverName = reader.GetString(2),
                    StartDate = reader.GetDateTime(3),
                    EndDate = reader.GetDateTime(4),
                    StartTime = reader.GetTimeSpan(5),
                    EndTime = reader.GetTimeSpan(6),
                    RecurrenceRule = reader.GetString(7),
                    ServiceType = reader.IsDBNull(8) ? null : reader.GetString(8)
                };
            }

            return null;
        }
    }
}
