using System;
using System.Collections.Generic;
using System.Linq;
using Npgsql;
using RecurrenceProblemSolution.Models;
using RecurrenceProblemSolution.Repository;

namespace RecurrenceProblemSolution.Services
{
    public static class DeleteService
    {
        private const int FEW_DELETIONS_THRESHOLD = 5;

        public static void DeleteScheduleFlow(NpgsqlConnection conn)
        {
            Console.WriteLine("\n=== Delete Schedule Occurrences ===");

            // Show available schedules
            ShowAvailableSchedules(conn);

            Console.Write("\nEnter schedule ID: ");
            if (!int.TryParse(Console.ReadLine(), out int scheduleId))
            {
                Console.WriteLine("❌ Invalid schedule ID");
                return;
            }

            // Get schedule pattern info
            var patternInfo = ScheduleRepository.GetSchedulePattern(conn, null, scheduleId);
            if (patternInfo == null)
            {
                Console.WriteLine("❌ Schedule not found");
                return;
            }

            Console.WriteLine($"\n📋 Schedule Details:");
            Console.WriteLine($"   Period: {patternInfo.StartDate:yyyy-MM-dd} to {patternInfo.EndDate:yyyy-MM-dd}");
            Console.WriteLine($"   Time: {patternInfo.StartTime} to {patternInfo.EndTime}");
            Console.WriteLine($"   Caregiver: {patternInfo.CaregiverName}");
            Console.WriteLine($"   Recurrence Rule: {patternInfo.RecurrenceRule}");

            Console.WriteLine("\nEnter dates to delete (comma-separated, yyyy-MM-dd format):");
            Console.WriteLine("Example: 2025-11-10,2025-11-15,2025-11-20");
            string input = Console.ReadLine() ?? "";

            var datesToDelete = new List<DateTime>();
            foreach (var dateStr in input.Split(','))
            {
                if (DateTime.TryParse(dateStr.Trim(), out DateTime date))
                {
                    datesToDelete.Add(date.Date);
                }
            }

            if (!datesToDelete.Any())
            {
                Console.WriteLine("❌ No valid dates provided");
                return;
            }

            datesToDelete = datesToDelete.OrderBy(d => d).Distinct().ToList();

            // Validate dates are within schedule range
            var invalidDates = datesToDelete.Where(d => d < patternInfo.StartDate || d > patternInfo.EndDate).ToList();
            if (invalidDates.Any())
            {
                Console.WriteLine($"\n⚠️  Warning: {invalidDates.Count} date(s) are outside schedule range and will be ignored");
                datesToDelete = datesToDelete.Where(d => d >= patternInfo.StartDate && d <= patternInfo.EndDate).ToList();
            }

            if (!datesToDelete.Any())
            {
                Console.WriteLine("❌ No valid dates to delete");
                return;
            }

            Console.WriteLine($"\n📋 You are about to delete {datesToDelete.Count} occurrence(s):");
            foreach (var date in datesToDelete)
            {
                Console.WriteLine($"   - {date:yyyy-MM-dd} ({date.DayOfWeek})");
            }

            // 🎯 SMART DELETION STRATEGY
            var strategy = DetermineDeletionStrategy(patternInfo, datesToDelete);

            Console.WriteLine($"\n🔍 Deletion Strategy: {strategy}");
            Console.Write("\nConfirm deletion? (y/N): ");
            if (!Console.ReadLine()?.Equals("y", StringComparison.OrdinalIgnoreCase) ?? true)
            {
                Console.WriteLine("❌ Deletion cancelled");
                return;
            }

            using var tran = conn.BeginTransaction();
            try
            {
                switch (strategy)
                {
                    case DeletionStrategyType.SplitPattern:
                        ExecuteSplitPatternDeletion(conn, tran, scheduleId, patternInfo, datesToDelete);
                        break;

                    case DeletionStrategyType.ExceptionList:
                        ExecuteExceptionListDeletion(conn, tran, scheduleId, datesToDelete);
                        break;

                    case DeletionStrategyType.ContiguousRange:
                        ExecuteContiguousRangeDeletion(conn, tran, scheduleId, patternInfo, datesToDelete);
                        break;
                }

                tran.Commit();
                Console.WriteLine($"✅ Successfully deleted {datesToDelete.Count} occurrence(s) using {strategy} strategy");
            }
            catch (Exception ex)
            {
                tran.Rollback();
                Console.WriteLine($"❌ Error: {ex.Message}");
            }
        }

        // Helper to show available schedules
        private static void ShowAvailableSchedules(NpgsqlConnection conn)
        {
            Console.WriteLine("\n=== Available Schedules ===");
            string sql = @"
                SELECT s.schedule_id, c.client_name, cg.caregiver_name, s.start_date, s.end_date, sp.recurrence_rule
                FROM schedule s
                JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
                JOIN client c ON s.client_id = c.client_id
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE sp.is_active = true
                ORDER BY s.schedule_id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                Console.WriteLine($"ID: {reader.GetInt32(0)} | " +
                                $"Client: {reader.GetString(1)} | " +
                                $"Caregiver: {reader.GetString(2)} | " +
                                $"Period: {reader.GetDateTime(3):yyyy-MM-dd} to {reader.GetDateTime(4):yyyy-MM-dd} | " +
                                $"Rule: {reader.GetString(5)}");
            }
            Console.WriteLine();
        }

        // Determine which deletion strategy to use
        private static DeletionStrategyType DetermineDeletionStrategy(SchedulePatternInfo pattern, List<DateTime> datesToDelete)
        {
            int deleteCount = datesToDelete.Count;

            // Strategy 1: Few deletions (< 5) → Split into multiple patterns
            if (deleteCount < FEW_DELETIONS_THRESHOLD)
            {
                return DeletionStrategyType.SplitPattern;
            }

            // Strategy 2: Check if it's a contiguous range
            if (IsContiguousRange(datesToDelete))
            {
                return DeletionStrategyType.ContiguousRange;
            }

            // Strategy 3: Many deletions OR irregular pattern → Exception list
            return DeletionStrategyType.ExceptionList;
        }

        // Check if dates form a contiguous range
        private static bool IsContiguousRange(List<DateTime> dates)
        {
            if (dates.Count <= 1) return false;

            var sorted = dates.OrderBy(d => d).ToList();
            for (int i = 1; i < sorted.Count; i++)
            {
                if ((sorted[i] - sorted[i - 1]).Days != 1)
                {
                    return false; // Gap found, not contiguous
                }
            }
            return true;
        }

        // Strategy 1: Split into multiple patterns (for few deletions)
        private static void ExecuteSplitPatternDeletion(NpgsqlConnection conn, NpgsqlTransaction tran, 
            int scheduleId, SchedulePatternInfo pattern, List<DateTime> datesToDelete)
        {
            Console.WriteLine("🔄 Using split pattern strategy...");

            // Create date ranges between deleted dates
            var ranges = new List<(DateTime Start, DateTime End)>();
            var allDates = new List<DateTime> { pattern.StartDate };
            allDates.AddRange(datesToDelete);
            allDates.Add(pattern.EndDate.AddDays(1)); // Sentinel

            DateTime currentStart = pattern.StartDate;

            foreach (var deleteDate in datesToDelete.OrderBy(d => d))
            {
                if (deleteDate > currentStart)
                {
                    // Add range before this deletion
                    ranges.Add((currentStart, deleteDate.AddDays(-1)));
                }
                currentStart = deleteDate.AddDays(1);
            }

            // Add final range after last deletion
            if (currentStart <= pattern.EndDate)
            {
                ranges.Add((currentStart, pattern.EndDate));
            }

            Console.WriteLine($"   Creating {ranges.Count} pattern(s)");

            // Update schedule dates to span entire range
            ScheduleRepository.UpdateScheduleDates(conn, tran, scheduleId, pattern.StartDate, pattern.EndDate);

            // Delete old patterns
            ScheduleRepository.DeleteSchedulePatterns(conn, tran, scheduleId);

            // Get caregiver ID
            int? caregiverId = ScheduleRepository.GetCaregiverIdByName(conn, pattern.CaregiverName);
            if (!caregiverId.HasValue)
            {
                throw new Exception($"Caregiver '{pattern.CaregiverName}' not found");
            }

            // Create new patterns for each range
            foreach (var range in ranges)
            {
                ScheduleRepository.InsertSchedulePattern(conn, tran, scheduleId, 
                    range.Start, range.End, 
                    pattern.StartTime, pattern.EndTime, 
                    caregiverId.Value, 
                    pattern.ServiceType, 
                    pattern.RecurrenceRule);
                
                Console.WriteLine($"   ✅ Created pattern: {range.Start:yyyy-MM-dd} to {range.End:yyyy-MM-dd}");
            }
        }

        // Strategy 2: Exception list approach (for many or irregular deletions)
        private static void ExecuteExceptionListDeletion(NpgsqlConnection conn, NpgsqlTransaction tran, 
            int scheduleId, List<DateTime> datesToDelete)
        {
            Console.WriteLine("🔄 Using exception list strategy...");

            // Insert exceptions into schedule_exception table
            string insertExceptionSql = @"
                INSERT INTO schedule_exception (schedule_id, exception_date, reason, created_on)
                VALUES (@schedule_id, @exception_date, @reason, NOW())
                ON CONFLICT (schedule_id, exception_date) DO NOTHING;
            ";

            int insertedCount = 0;
            foreach (var date in datesToDelete)
            {
                using var cmd = new NpgsqlCommand(insertExceptionSql, conn, tran);
                cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
                cmd.Parameters.AddWithValue("@exception_date", date.Date);
                cmd.Parameters.AddWithValue("@reason", "User deleted occurrence");

                insertedCount += cmd.ExecuteNonQuery();
            }

            Console.WriteLine($"   ✅ Added {insertedCount} exception(s) to schedule");
        }

        // Strategy 3: Contiguous range deletion (split into before/after)
        private static void ExecuteContiguousRangeDeletion(NpgsqlConnection conn, NpgsqlTransaction tran, 
            int scheduleId, SchedulePatternInfo pattern, List<DateTime> datesToDelete)
        {
            Console.WriteLine("🔄 Using contiguous range deletion strategy...");

            DateTime rangeStart = datesToDelete.Min();
            DateTime rangeEnd = datesToDelete.Max();

            Console.WriteLine($"   Deleting range: {rangeStart:yyyy-MM-dd} to {rangeEnd:yyyy-MM-dd}");

            var ranges = new List<(DateTime Start, DateTime End)>();

            // Pattern before deletion
            if (pattern.StartDate < rangeStart)
            {
                ranges.Add((pattern.StartDate, rangeStart.AddDays(-1)));
            }

            // Pattern after deletion
            if (pattern.EndDate > rangeEnd)
            {
                ranges.Add((rangeEnd.AddDays(1), pattern.EndDate));
            }

            if (!ranges.Any())
            {
                Console.WriteLine("   ⚠️  This would delete the entire schedule. Marking as inactive instead.");
                ScheduleRepository.MarkScheduleInactive(conn, scheduleId, "Entire schedule deleted via range deletion");
                return;
            }

            Console.WriteLine($"   Creating {ranges.Count} pattern(s)");

            // Update schedule dates
            ScheduleRepository.UpdateScheduleDates(conn, tran, scheduleId, ranges[0].Start, ranges[^1].End);

            // Delete old patterns
            ScheduleRepository.DeleteSchedulePatterns(conn, tran, scheduleId);

            // Get caregiver ID
            int? caregiverId = ScheduleRepository.GetCaregiverIdByName(conn, pattern.CaregiverName);
            if (!caregiverId.HasValue)
            {
                throw new Exception($"Caregiver '{pattern.CaregiverName}' not found");
            }

            // Create new patterns
            foreach (var range in ranges)
            {
                ScheduleRepository.InsertSchedulePattern(conn, tran, scheduleId,
                    range.Start, range.End,
                    pattern.StartTime, pattern.EndTime,
                    caregiverId.Value,
                    pattern.ServiceType,
                    pattern.RecurrenceRule);

                Console.WriteLine($"   ✅ Created pattern: {range.Start:yyyy-MM-dd} to {range.End:yyyy-MM-dd}");
            }
        }
    }

    public enum DeletionStrategyType
    {
        SplitPattern,      // Few deletions (< 5) - split into multiple patterns
        ExceptionList,     // Many deletions or irregular - use exception table
        ContiguousRange    // Contiguous range - split into before/after
    }
}
