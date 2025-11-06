using System;
using System.Collections.Generic;
using System.Linq;
using Npgsql;
using RecurrenceProblemSolution.Models;

namespace RecurrenceProblemSolution.Repositories
{
    public static class DatabaseRepository
    {
        public static int? GetClientIdByName(NpgsqlConnection conn, string clientName)
        {
            string sql = "SELECT client_id FROM client WHERE client_name = @client_name;";
            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@client_name", clientName);
            var result = cmd.ExecuteScalar();
            return result as int?;
        }

        public static int? GetCaregiverIdByName(NpgsqlConnection conn, string caregiverName)
        {
            string sql = "SELECT caregiver_id FROM caregiver WHERE caregiver_name = @caregiver_name;";
            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@caregiver_name", caregiverName);
            var result = cmd.ExecuteScalar();
            return result as int?;
        }

        public static int InsertSchedule(NpgsqlConnection conn, NpgsqlTransaction tran,
            int clientId, DateTime startDate, DateTime endDate, string recurrenceRule)
        {
            string sql = @"
                INSERT INTO schedule (client_id, start_date, end_date, recurrence_rule, created_on)
                VALUES (@client_id, @start_date, @end_date, @recurrence_rule, NOW())
                RETURNING schedule_id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@client_id", clientId);
            cmd.Parameters.AddWithValue("@start_date", startDate);
            cmd.Parameters.AddWithValue("@end_date", endDate);
            cmd.Parameters.AddWithValue("@recurrence_rule", recurrenceRule);

            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public static void InsertSchedulePatternWithDetails(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId,
            DateTime startDate, DateTime endDate, TimeSpan startTime, TimeSpan endTime,
            int caregiverId, string? serviceType, string recurrenceRule)
        {
            string sql = @"
                INSERT INTO schedule_pattern (schedule_id, caregiver_id, start_date, end_date, start_time, end_time, 
                                            service_type, recurrence_rule)
                VALUES (@schedule_id, @caregiver_id, @start_date, @end_date, @start_time, @end_time, 
                        @service_type, @recurrence_rule);
            ";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
            cmd.Parameters.AddWithValue("@caregiver_id", caregiverId);
            cmd.Parameters.AddWithValue("@start_date", startDate);
            cmd.Parameters.AddWithValue("@end_date", endDate);
            cmd.Parameters.AddWithValue("@start_time", startTime);
            cmd.Parameters.AddWithValue("@end_time", endTime);
            cmd.Parameters.AddWithValue("@service_type", serviceType ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@recurrence_rule", recurrenceRule);

            cmd.ExecuteNonQuery();
        }

        public static void ShowAvailableSchedules(NpgsqlConnection conn)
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

        public static (DateTime StartDate, DateTime EndDate, string RecurrenceRule, int PatternId, TimeSpan StartTime, TimeSpan EndTime, int CaregiverId, string? ServiceType)?
            GetPatternInfo(NpgsqlConnection conn, int scheduleId)
        {
            string sql = @"
                SELECT start_date, end_date, recurrence_rule, pattern_id, 
                       start_time, end_time, caregiver_id, service_type
                FROM schedule_pattern
                WHERE schedule_id = @schedule_id
                  AND is_active = true
                LIMIT 1;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@schedule_id", scheduleId);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return (
                    reader.GetDateTime(0),
                    reader.GetDateTime(1),
                    reader.GetString(2),
                    reader.GetInt32(3),
                    reader.GetTimeSpan(4),
                    reader.GetTimeSpan(5),
                    reader.GetInt32(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7)
                );
            }

            return null;
        }

        public static void ExecutePatternSplitDeletion(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId, List<PatternSplitInfo> splits, string reason)
        {
            // Get current pattern info
            var patternInfo = GetPatternInfo(conn, scheduleId);
            if (patternInfo == null)
            {
                throw new Exception("Pattern not found");
            }

            // Mark old pattern as inactive
            string deactivateSql = @"
                UPDATE schedule_pattern
                SET is_active = false,
                    modified_on = NOW()
                WHERE schedule_id = @schedule_id
                  AND is_active = true;
            ";

            using (var cmd = new NpgsqlCommand(deactivateSql, conn, tran))
            {
                cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
                cmd.ExecuteNonQuery();
            }

            // Create new patterns for each split
            string insertSql = @"
                INSERT INTO schedule_pattern 
                    (schedule_id, caregiver_id, start_date, end_date, start_time, end_time, service_type, recurrence_rule, is_active, created_on)
                VALUES 
                    (@schedule_id, @caregiver_id, @start_date, @end_date, @start_time, @end_time, @service_type, @recurrence_rule, true, NOW());
            ";

            foreach (var split in splits)
            {
                using var cmd = new NpgsqlCommand(insertSql, conn, tran);
                cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
                cmd.Parameters.AddWithValue("@caregiver_id", patternInfo.Value.CaregiverId);
                cmd.Parameters.AddWithValue("@start_date", split.RangeStart);
                cmd.Parameters.AddWithValue("@end_date", split.RangeEnd);
                cmd.Parameters.AddWithValue("@start_time", patternInfo.Value.StartTime);
                cmd.Parameters.AddWithValue("@end_time", patternInfo.Value.EndTime);
                cmd.Parameters.AddWithValue("@service_type", patternInfo.Value.ServiceType ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@recurrence_rule", split.RecurrenceRule);

                cmd.ExecuteNonQuery();
            }

            Console.WriteLine($"   ?? Created {splits.Count} new pattern(s) from split");
        }

        public static void ExecuteExceptionListDeletion(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId, List<DateTime> datesToDelete, string reason)
        {
            foreach (var date in datesToDelete)
            {
                string sql = @"
                    INSERT INTO schedule_exceptions 
                        (schedule_id, occurrence_date, reason, deleted_at, is_active)
                    VALUES 
                        (@schedule_id, @occurrence_date, @reason, NOW(), true)
                    ON CONFLICT (schedule_id, occurrence_date) 
                    DO UPDATE SET 
                        is_active = true,
                        deleted_at = NOW(),
                        reason = EXCLUDED.reason;
                ";

                using var cmd = new NpgsqlCommand(sql, conn, tran);
                cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
                cmd.Parameters.AddWithValue("@occurrence_date", date);
                cmd.Parameters.AddWithValue("@reason", string.IsNullOrWhiteSpace(reason) ? DBNull.Value : reason);

                cmd.ExecuteNonQuery();
            }

            Console.WriteLine($"   ?? Added {datesToDelete.Count} exception(s) to schedule_exceptions table");
        }

        public static (int ScheduleId, string ClientName)[] GetClientNamesForSchedules(NpgsqlConnection conn, List<int> scheduleIds)
        {
            if (!scheduleIds.Any()) return Array.Empty<(int, string)>();
            var scheduleClientMap = new List<(int, string)>();
            string clientSql = @"
                SELECT s.schedule_id, c.client_name
                FROM schedule s
                JOIN client c ON s.client_id = c.client_id
                WHERE s.schedule_id = ANY(@schedule_ids);
            ";

            using var cmd = new NpgsqlCommand(clientSql, conn);
            cmd.Parameters.AddWithValue("@schedule_ids", scheduleIds.ToArray());
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                scheduleClientMap.Add((reader.GetInt32(0), reader.GetString(1)));
            }

            return scheduleClientMap.ToArray();
        }

        public static void ViewInactiveSchedules(NpgsqlConnection conn)
        {
            Console.WriteLine("\n=== Inactive Schedules ===");

            string sql = @"
                SELECT s.schedule_id, c.client_name, cg.caregiver_name, 
                       sp.start_date, sp.end_date, sp.modified_on,
                       COUNT(*) as pattern_count
                FROM schedule s
                JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
                JOIN client c ON s.client_id = c.client_id
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE sp.is_active = false
                GROUP BY s.schedule_id, c.client_name, cg.caregiver_name, 
                         sp.start_date, sp.end_date, sp.modified_on
                ORDER BY sp.modified_on DESC;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();

            int count = 0;
            while (reader.Read())
            {
                count++;
                Console.WriteLine($"Schedule {reader.GetInt32(0)}: {reader.GetString(1)} ? {reader.GetString(2)}");
                Console.WriteLine($"   Period: {reader.GetDateTime(3):yyyy-MM-dd} to {reader.GetDateTime(4):yyyy-MM-dd}");
                Console.WriteLine($"   Deleted: {reader.GetDateTime(5):yyyy-MM-dd HH:mm}");
                Console.WriteLine($"   Patterns: {reader.GetInt32(6)}");
                Console.WriteLine();
            }

            if (count == 0)
            {
                Console.WriteLine("No inactive schedules found");
            }
        }

        public static void ViewDeletedOccurrences(NpgsqlConnection conn)
        {
            Console.WriteLine("\n=== Deleted Occurrences (Exceptions) ===");

            string sql = @"
                SELECT se.exception_id, se.schedule_id, c.client_name, cg.caregiver_name,
                       se.occurrence_date, se.reason, se.deleted_at
                FROM schedule_exceptions se
                JOIN schedule s ON se.schedule_id = s.schedule_id
                JOIN client c ON s.client_id = c.client_id
                JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE se.is_active = true
                ORDER BY se.deleted_at DESC
                LIMIT 50;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();

            int count = 0;
            while (reader.Read())
            {
                count++;
                Console.WriteLine($"Exception {reader.GetInt32(0)} | Schedule {reader.GetInt32(1)}");
                Console.WriteLine($"   {reader.GetString(2)} ? {reader.GetString(3)}");
                Console.WriteLine($"   Date: {reader.GetDateTime(4):yyyy-MM-dd}");
                if (!reader.IsDBNull(5))
                    Console.WriteLine($"   Reason: {reader.GetString(5)}");
                Console.WriteLine($"   Deleted: {reader.GetDateTime(6):yyyy-MM-dd HH:mm}");
                Console.WriteLine();
            }

            if (count == 0)
            {
                Console.WriteLine("No deleted occurrences found");
            }
        }

        public static void RecoverInactiveSchedule(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId)
        {
            string sql = @"
                UPDATE schedule_pattern 
                SET is_active = true,
                    modified_on = NOW()
                WHERE schedule_id = @id
                  AND is_active = false
                RETURNING pattern_id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@id", scheduleId);

            int recoveredCount = 0;
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) recoveredCount++;

            Console.WriteLine($"? Recovered {recoveredCount} pattern(s) for schedule {scheduleId}");
        }

        public static void RecoverDeletedOccurrences(NpgsqlConnection conn, NpgsqlTransaction tran, int[] exceptionIds)
        {
            string sql = @"
                UPDATE schedule_exceptions
                SET is_active = false
                WHERE exception_id = ANY(@exception_ids);
            ";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@exception_ids", exceptionIds);

            int recoveredCount = cmd.ExecuteNonQuery();
            Console.WriteLine($"? Recovered {recoveredCount} occurrence(s)");
        }

        // Methods used by SimplifiedConflictDetector
        public static List<PatternData> FetchPatternsWithThreshold(NpgsqlConnection conn, DateTime taskStartDate, DateTime taskEndDate, int? excludeScheduleId, int? filterCaregiverId, string? filterCaregiverName)
        {
            var patterns = new List<PatternData>();
            var extendedStartDate = taskStartDate.AddDays(-Program.WEEKLY_THRESHOLD_DAYS);
            var extendedEndDate = taskEndDate.AddDays(Program.WEEKLY_THRESHOLD_DAYS);

            var whereConditions = new List<string>
            {
                "sp.is_active = true",
                "sp.start_date <= @extended_end_date",
                "sp.end_date >= @extended_start_date"
            };

            if (excludeScheduleId.HasValue)
                whereConditions.Add("sp.schedule_id != @exclude_schedule_id");

            if (filterCaregiverId.HasValue)
                whereConditions.Add("sp.caregiver_id = @filter_caregiver_id");
            else if (!string.IsNullOrEmpty(filterCaregiverName))
                whereConditions.Add("LOWER(cg.caregiver_name) = LOWER(@filter_caregiver_name)");

            string sql = $@"
                SELECT 
                    sp.pattern_id,
                    sp.schedule_id,
                    sp.start_date,
                    sp.end_date,
                    sp.start_time,
                    sp.end_time,
                    sp.caregiver_id,
                    cg.caregiver_name,
                    sp.recurrence_rule,
                    sp.service_type
                FROM schedule_pattern sp
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                JOIN schedule s ON sp.schedule_id = s.schedule_id
                WHERE {string.Join(" AND ", whereConditions)}
                ORDER BY sp.start_date, sp.start_time;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@extended_start_date", extendedStartDate);
            cmd.Parameters.AddWithValue("@extended_end_date", extendedEndDate);

            if (excludeScheduleId.HasValue)
                cmd.Parameters.AddWithValue("@exclude_schedule_id", excludeScheduleId.Value);

            if (filterCaregiverId.HasValue)
                cmd.Parameters.AddWithValue("@filter_caregiver_id", filterCaregiverId.Value);
            else if (!string.IsNullOrEmpty(filterCaregiverName))
                cmd.Parameters.AddWithValue("@filter_caregiver_name", filterCaregiverName);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                patterns.Add(new PatternData
                {
                    PatternId = reader.GetInt32(0),
                    ScheduleId = reader.GetInt32(1),
                    StartDate = reader.GetDateTime(2),
                    EndDate = reader.GetDateTime(3),
                    StartTime = reader.GetTimeSpan(4),
                    EndTime = reader.GetTimeSpan(5),
                    CaregiverId = reader.GetInt32(6),
                    CaregiverName = reader.GetString(7),
                    RecurrenceRule = reader.IsDBNull(8) ? "" : reader.GetString(8),
                    ServiceType = reader.IsDBNull(9) ? null : reader.GetString(9)
                });
            }

            return patterns;
        }

        public static Dictionary<int, CaregiverData> FetchCaregiverData(NpgsqlConnection conn, List<int> caregiverIds)
        {
            var caregiverData = new Dictionary<int, CaregiverData>();
            if (!caregiverIds.Any()) return caregiverData;

            string caregiverSql = @"
                SELECT 
                    cg.caregiver_id,
                    cg.caregiver_name,
                    cc.max_daily_hours,
                    cc.max_weekly_hours,
                    cc.license_expiry,
                    cc.insurance_expiry,
                    cc.certification_expiry,
                    cc.max_distance_miles
                FROM caregiver cg
                LEFT JOIN caregiver_constraints cc ON cg.caregiver_id = cc.caregiver_id AND cc.is_active = true
                WHERE cg.caregiver_id = ANY(@caregiver_ids);
            ";

            using (var cmd = new NpgsqlCommand(caregiverSql, conn))
            {
                cmd.Parameters.AddWithValue("@caregiver_ids", caregiverIds.ToArray());
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    int caregiverId = reader.GetInt32(0);
                    caregiverData[caregiverId] = new CaregiverData
                    {
                        CaregiverId = caregiverId,
                        CaregiverName = reader.GetString(1),
                        MaxDailyHours = reader.IsDBNull(2) ? 16 : reader.GetInt32(2),
                        MaxWeeklyHours = reader.IsDBNull(3) ? 60 : reader.GetInt32(3),
                        LicenseExpiry = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                        InsuranceExpiry = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                        CertificationExpiry = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                        MaxDistanceMiles = reader.IsDBNull(6) ? null : reader.GetDouble(7)
                    };
                }
            }

            string unavailabilitySql = @"
                SELECT 
                    caregiver_id,
                    start_date,
                    end_date,
                    start_time,
                    end_time,
                    reason
                FROM caregiver_unavailability
                WHERE caregiver_id = ANY(@caregiver_ids);
            ";

            using (var cmd = new NpgsqlCommand(unavailabilitySql, conn))
            {
                cmd.Parameters.AddWithValue("@caregiver_ids", caregiverIds.ToArray());
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    int caregiverId = reader.GetInt32(0);
                    if (caregiverData.ContainsKey(caregiverId))
                    {
                        caregiverData[caregiverId].UnavailablePeriods.Add(new UnavailabilityPeriod
                        {
                            StartDate = reader.GetDateTime(1),
                            EndDate = reader.GetDateTime(2),
                            StartTime = reader.IsDBNull(3) ? null : reader.GetTimeSpan(3),
                            EndTime = reader.IsDBNull(4) ? null : reader.GetTimeSpan(4),
                            Reason = reader.IsDBNull(5) ? "" : reader.GetString(5)
                        });
                    }
                }
            }

            string preferencesSql = @"
                SELECT 
                    ccp.caregiver_id,
                    c.client_name
                FROM caregiver_client_preferences ccp
                JOIN client c ON ccp.client_id = c.client_id
                WHERE ccp.caregiver_id = ANY(@caregiver_ids)
                  AND ccp.preference_type = 'NOT_PREFERRED';
            ";

            using (var cmd = new NpgsqlCommand(preferencesSql, conn))
            {
                cmd.Parameters.AddWithValue("@caregiver_ids", caregiverIds.ToArray());
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    int caregiverId = reader.GetInt32(0);
                    string clientName = reader.GetString(1);
                    if (caregiverData.ContainsKey(caregiverId))
                    {
                        caregiverData[caregiverId].NotPreferredClients.Add(clientName);
                    }
                }
            }

            return caregiverData;
        }

        public static HashSet<(int scheduleId, DateTime date)> LoadExcludedDates(NpgsqlConnection conn, DateTime rangeStart, DateTime rangeEnd)
        {
            var excludedDates = new HashSet<(int scheduleId, DateTime date)>();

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
                Console.WriteLine("   ??  schedule_exceptions table not found - skipping exception check");
            }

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
                Console.WriteLine("   ??  shift_execution table not found - skipping execution check");
            }

            return excludedDates;
        }
    }
}
