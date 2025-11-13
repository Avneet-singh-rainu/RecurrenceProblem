using System;
using System.Collections.Generic;
using System.Linq;
using Npgsql;
using RecurrenceProblemSolution.Models;
using RecurrenceProblemSolution.Repository;

namespace RecurrenceProblemSolution.Services
{
    public static class InsertService
    {
        public static void InsertScheduleFlow(NpgsqlConnection conn)
        {
            Console.WriteLine("\n=== Insert New Schedule ===");
            Console.Write("Enter client name: ");
            string clientName = Console.ReadLine()!;
            Console.Write("Enter caregiver name: ");
            string caregiverName = Console.ReadLine()!;
            Console.Write("Enter start date (yyyy-MM-dd): ");
            DateTime startDate = DateTime.Parse(Console.ReadLine()!);
            Console.Write("Enter end date (yyyy-MM-dd): ");
            DateTime endDate = DateTime.Parse(Console.ReadLine()!);
            Console.Write("Enter start time (HH:mm): ");
            TimeSpan startTime = TimeSpan.Parse(Console.ReadLine()!);
            Console.Write("Enter end time (HH:mm): ");
            TimeSpan endTime = TimeSpan.Parse(Console.ReadLine()!);
            Console.Write("Enter recurrence rule (e.g., '3 1 135'): ");
            string recurrenceRule = Console.ReadLine()!;
            Console.Write("Enter service type (optional): ");
            string? serviceType = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(serviceType)) serviceType = null;

            // Create new schedule request
            var newSchedule = new NewScheduleRequest
            {
                ClientName = clientName,
                CaregiverName = caregiverName,
                StartDate = startDate,
                EndDate = endDate,
                StartTime = startTime,
                EndTime = endTime,
                RecurrenceRule = recurrenceRule,
                ServiceType = serviceType
            };

            Console.WriteLine("\n🔍 Checking for conflicts...");

            // Get caregiver ID for the new schedule
            int? newCaregiverId = ScheduleRepository.GetCaregiverIdByName(conn, newSchedule.CaregiverName);
            if (!newCaregiverId.HasValue)
            {
                Console.WriteLine($"❌ Caregiver '{newSchedule.CaregiverName}' not found in database");
                return;
            }

            // First, fetch patterns with threshold, filtering by the new caregiver to check their existing schedules
            var patterns = ScheduleRepository.FetchPatternsWithThreshold(
                conn,
                newSchedule.StartDate,
                newSchedule.EndDate,
                excludeScheduleId: null,
                filterCaregiverId: newCaregiverId.Value
            );

            // Fetch caregiver data for the single caregiver
            var caregiverData = ScheduleRepository.FetchSingleCaregiverData(conn, newCaregiverId.Value);

            if (caregiverData == null)
            {
                Console.WriteLine($"❌ Could not fetch data for caregiver '{newSchedule.CaregiverName}'");
                return;
            }

            // Now use MaterializeAndDetectConflicts to get existing conflicts
            var (shifts, existingConflicts,usageSummary) = ConflictDetectionService.MaterializeAndDetectConflicts(
                conn,
                patterns,
                newSchedule.StartDate,
                newSchedule.EndDate,
                caregiverData,
                newSchedule
            );

            // Convert to old format for display compatibility
            var conflicts = existingConflicts.Select(c => new ScheduleConflict
            {
                Type = c.Type.ToString(),
                Description = c.Description,
                Date = c.AffectedDate ?? newSchedule.StartDate,
                Severity = c.Severity,
                CaregiverName = c.CaregiverName,
                ClientName = c.ClientName
            }).ToList();

            if (conflicts.Any())
            {
                Console.WriteLine($"\n⚠️ Found {conflicts.Count} potential conflicts:");
                Console.WriteLine(new string('=', 60));
                // Group conflicts by date for better readability
                var conflictsByDate = conflicts.GroupBy(c => c.Date.Date).OrderBy(g => g.Key);
                foreach (var dateGroup in conflictsByDate)
                {
                    Console.WriteLine($"\n📅 {dateGroup.Key:yyyy-MM-dd} ({dateGroup.Key.DayOfWeek}):");
                    foreach (var conflict in dateGroup.OrderBy(c => c.Severity))
                    {
                        string severityIcon = conflict.Severity switch
                        {
                            "Critical" => "🔴",
                            "High" => "🟠",
                            "Medium" => "🟡",
                            "Low" => "🟢",
                            _ => "⚪"
                        };
                        Console.WriteLine($" {severityIcon} [{conflict.Type}] {conflict.Description}");
                    }
                }
                Console.WriteLine(new string('=', 60));
                Console.WriteLine("\nOptions:");
                Console.WriteLine("1. Ignore conflicts and proceed");
                Console.WriteLine("2. Cancel insertion");
                Console.Write("\nEnter choice (1-2): ");
                string choice = Console.ReadLine() ?? "";
                if (choice != "1")
                {
                    Console.WriteLine("❌ Schedule insertion cancelled.");
                    return;
                }
                Console.WriteLine("\n⚠️ Proceeding with conflicts ignored...");
            }
            else
            {
                Console.WriteLine("✅ No conflicts detected.");
            }

            // Proceed with insertion
            using var tran = conn.BeginTransaction();
            try
            {
                // Get client ID
                int? clientId = ScheduleRepository.GetClientIdByName(conn, clientName);
                if (!clientId.HasValue)
                {
                    Console.WriteLine($"❌ Client '{clientName}' not found in database. Please add the client first.");
                    return;
                }
                // Get caregiver ID
                int? caregiverId = ScheduleRepository.GetCaregiverIdByName(conn, caregiverName);
                if (!caregiverId.HasValue)
                {
                    Console.WriteLine($"❌ Caregiver '{caregiverName}' not found in database. Please add the caregiver first.");
                    return;
                }
                int scheduleId = ScheduleRepository.InsertSchedule(conn, tran, clientId.Value, startDate, endDate, recurrenceRule);
                ScheduleRepository.InsertSchedulePattern(conn, tran, scheduleId, startDate, endDate, startTime, endTime,
                    caregiverId.Value, serviceType, recurrenceRule);
                // insert or update the auth limit
                RecordPatternAuthorizationUsage(conn, tran, usageSummary, clientId.Value, caregiverId.Value);
                tran.Commit();
                Console.WriteLine($"\n✅ Schedule inserted successfully (ID: {scheduleId})");
                if (conflicts.Any())
                {
                    Console.WriteLine($"⚠️ Note: {conflicts.Count} conflicts were ignored as requested.");
                }
            }
            catch (Exception ex)
            {
                tran.Rollback();
                Console.WriteLine($"❌ Error: {ex.Message}");
            }
        }
        private static void RecordPatternAuthorizationUsage(
    NpgsqlConnection conn,
    NpgsqlTransaction tran,
    PatternUsageSummary summary,
    int clientId,
    int caregiverId)
        {
            const string sql = @"
        INSERT INTO public.client_authorization_usage
            (authorization_id, client_id, caregiver_id, pattern_id,
             hours_used, visits_used, service_type, notes)
        VALUES
            ((
                SELECT authorization_id
                FROM public.client_authorization
                WHERE client_id = @client_id
                  AND (service_type = @service_type OR @service_type IS NULL)
                  AND is_active = TRUE
                LIMIT 1
             ),
             @client_id, @caregiver_id, @pattern_id,
             @hours_used, @visits_used, @service_type,
             @notes);";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@client_id", clientId);
            cmd.Parameters.AddWithValue("@caregiver_id", caregiverId);
            cmd.Parameters.AddWithValue("@pattern_id", summary.PatternId);
            cmd.Parameters.AddWithValue("@hours_used", (decimal)summary.TotalHours);
            cmd.Parameters.AddWithValue("@visits_used", summary.TotalVisits);
            cmd.Parameters.AddWithValue("@service_type", summary.ServiceType ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@notes", $"Pattern total: {summary.TotalHours}h, {summary.TotalVisits} visits");
            cmd.ExecuteNonQuery();
        }
    }
}
