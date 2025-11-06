using System;
using System.Collections.Generic;
using System.Linq;
using Npgsql;
using RecurrenceProblemSolution.Models;

namespace RecurrenceProblemSolution.Repository
{
    public class ScheduleRepository
    {
        // Week start day configuration
        public static DayOfWeek WEEK_START_DAY = DayOfWeek.Wednesday;
        public const int WEEKLY_THRESHOLD_DAYS = 7;

        // ========================================
        // PATTERN FETCHING
        // ========================================

        // Fetch patterns with extended date range and optional filters
        // Time Complexity: O(P log P) where P is the number of patterns fetched
        //   - Database query with WHERE clauses and JOIN: O(P) with proper indexes
        //   - ORDER BY clause: O(P log P) for sorting
        // Space Complexity: O(P) where P is the number of patterns returned
        //   - Stores all matching patterns in memory
        public static List<PatternData> FetchPatternsWithThreshold(
            NpgsqlConnection conn,
            DateTime taskStartDate,
            DateTime taskEndDate,
            int? excludeScheduleId = null,
            int? filterCaregiverId = null,
            string? filterCaregiverName = null)
        {
            var patterns = new List<PatternData>();

            // Extend date range by WEEKLY_THRESHOLD_DAYS
            var extendedStartDate = taskStartDate.AddDays(-WEEKLY_THRESHOLD_DAYS);
            var extendedEndDate = taskEndDate.AddDays(WEEKLY_THRESHOLD_DAYS);

            var filterInfo = "";
            if (filterCaregiverId.HasValue)
                filterInfo = $" (Caregiver ID: {filterCaregiverId})";
            else if (!string.IsNullOrEmpty(filterCaregiverName))
                filterInfo = $" (Caregiver: {filterCaregiverName})";

            Console.WriteLine($"Fetching patterns from {extendedStartDate:yyyy-MM-dd} to {extendedEndDate:yyyy-MM-dd}{filterInfo}");

            // Build WHERE conditions dynamically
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
                    sp.service_type,
                    sp.client_location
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
                    ServiceType = reader.IsDBNull(9) ? null : reader.GetString(9),
                    ClientLocation = reader.IsDBNull(10) ? "" : reader.GetString(10)
                });
            }

            Console.WriteLine($"   Fetched {patterns.Count} patterns");
            return patterns;
        }

        // Get schedule pattern
        // Time Complexity: O(1) - Single record lookup with LIMIT 1
        // Space Complexity: O(1) - Returns single pattern or null
        public static SchedulePatternInfo? GetSchedulePattern(NpgsqlConnection conn, NpgsqlTransaction? tran, int scheduleId)
        {
            string sql = @"
                SELECT sp.pattern_id, sp.schedule_id, sp.start_date, sp.end_date, sp.start_time, sp.end_time,
                       sp.recurrence_rule, sp.service_type, cg.caregiver_name
                FROM schedule_pattern sp
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE sp.schedule_id = @schedule_id AND sp.is_active = true
                ORDER BY sp.start_date
                LIMIT 1;
            ";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@schedule_id", scheduleId);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new SchedulePatternInfo
                {
                    PatternId = reader.GetInt32(0),
                    ScheduleId = reader.GetInt32(1),
                    StartDate = reader.GetDateTime(2),
                    EndDate = reader.GetDateTime(3),
                    StartTime = reader.GetTimeSpan(4),
                    EndTime = reader.GetTimeSpan(5),
                    RecurrenceRule = reader.IsDBNull(6) ? "" : reader.GetString(6),
                    ServiceType = reader.IsDBNull(7) ? null : reader.GetString(7),
                    CaregiverName = reader.GetString(8)
                };
            }

            return null;
        }

        // Get all schedule patterns for a caregiver
        // Time Complexity: O(N log N) where N is the number of patterns for the caregiver
        //   - Database query with JOIN and WHERE: O(N) with proper indexes
        //   - ORDER BY clause: O(N log N) for sorting
        // Space Complexity: O(N) - Stores all patterns for the caregiver
        public static List<SchedulePatternInfo> GetSchedulePatternsByCaregiver(NpgsqlConnection conn, string caregiverName)
        {
            var patterns = new List<SchedulePatternInfo>();

            string sql = @"
                SELECT sp.pattern_id, sp.schedule_id, sp.start_date, sp.end_date, 
                       sp.start_time, sp.end_time, sp.recurrence_rule, sp.service_type, cg.caregiver_name
                FROM schedule_pattern sp
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                JOIN schedule s ON sp.schedule_id = s.schedule_id
                WHERE LOWER(cg.caregiver_name) = LOWER(@caregiver_name) AND s.is_active = true
                ORDER BY sp.start_date, sp.start_time;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@caregiver_name", caregiverName);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                patterns.Add(new SchedulePatternInfo
                {
                    PatternId = reader.GetInt32(0),
                    ScheduleId = reader.GetInt32(1),
                    StartDate = reader.GetDateTime(2),
                    EndDate = reader.GetDateTime(3),
                    StartTime = reader.GetTimeSpan(4),
                    EndTime = reader.GetTimeSpan(5),
                    RecurrenceRule = reader.IsDBNull(6) ? "" : reader.GetString(6),
                    ServiceType = reader.IsDBNull(7) ? null : reader.GetString(7),
                    CaregiverName = reader.GetString(8)
                });
            }

            return patterns;
        }

        // ========================================
        // CAREGIVER DATA
        // ========================================

        // Fetch all caregiver details (compliance, preferences, unavailability, limits)
        // Time Complexity: O(C + U + PR) where:
        //   - C is the number of caregivers
        //   - U is the total number of unavailability periods across all caregivers
        //   - PR is the total number of preference records
        //   - Three sequential database queries executed
        // Space Complexity: O(C + U + PR) - Stores all caregiver data, unavailability, and preferences
        public static Dictionary<int, CaregiverData> FetchCaregiverData(
            NpgsqlConnection conn,
            List<int> caregiverIds)
        {
            var caregiverData = new Dictionary<int, CaregiverData>();

            if (!caregiverIds.Any()) return caregiverData;

            Console.WriteLine($"Fetching data for {caregiverIds.Count} caregivers...");

            // Fetch basic caregiver info with constraints
            string caregiverSql = @"
                SELECT 
                    c.caregiver_id, 
                    c.caregiver_name, 
                    c.home_location,
                    COALESCE(cc.max_daily_hours, 16) as max_daily_hours, 
                    COALESCE(cc.max_weekly_hours, 60) as max_weekly_hours,
                    cc.max_distance_miles,
                    cc.license_expiry,
                    cc.insurance_expiry,
                    cc.certification_expiry
                FROM caregiver c
                LEFT JOIN caregiver_constraints cc ON c.caregiver_id = cc.caregiver_id AND cc.is_active = TRUE
                WHERE c.caregiver_id = ANY(@caregiver_ids);
            ";

            using (var cmd = new NpgsqlCommand(caregiverSql, conn))
            {
                cmd.Parameters.AddWithValue("@caregiver_ids", caregiverIds.ToArray());

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var caregiverId = reader.GetInt32(0);
                    caregiverData[caregiverId] = new CaregiverData
                    {
                        CaregiverId = caregiverId,
                        CaregiverName = reader.GetString(1),
                        HomeLocation = reader.IsDBNull(2) ? "" : reader.GetString(2),
                        MaxDailyHours = reader.IsDBNull(3) ? 16 : reader.GetInt32(3),
                        MaxWeeklyHours = reader.IsDBNull(4) ? 60 : reader.GetInt32(4),
                        MaxDistanceMiles = reader.IsDBNull(5) ? null : reader.GetDouble(5),
                        LicenseExpiry = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                        InsuranceExpiry = reader.IsDBNull(7) ? null : reader.GetDateTime(7),
                        CertificationExpiry = reader.IsDBNull(8) ? null : reader.GetDateTime(8)
                    };
                }
            }

            // Fetch unavailability periods
            string unavailabilitySql = @"
                SELECT caregiver_id, start_date, end_date, start_time, end_time, reason
                FROM caregiver_unavailability
                WHERE caregiver_id = ANY(@caregiver_ids);
            ";

            using (var cmd = new NpgsqlCommand(unavailabilitySql, conn))
            {
                cmd.Parameters.AddWithValue("@caregiver_ids", caregiverIds.ToArray());

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var caregiverId = reader.GetInt32(0);
                    if (caregiverData.TryGetValue(caregiverId, out var data))
                    {
                        data.UnavailablePeriods.Add(new UnavailabilityPeriod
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

            // Fetch client preferences (not preferred clients)
            string preferencesSql = @"
                SELECT cp.caregiver_id, c.client_name
                FROM caregiver_client_preferences cp
                JOIN client c ON cp.client_id = c.client_id
                WHERE cp.caregiver_id = ANY(@caregiver_ids) AND cp.preference_type = 'NOT_PREFERRED';
            ";

            using (var cmd = new NpgsqlCommand(preferencesSql, conn))
            {
                cmd.Parameters.AddWithValue("@caregiver_ids", caregiverIds.ToArray());

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var caregiverId = reader.GetInt32(0);
                    if (caregiverData.TryGetValue(caregiverId, out var data))
                    {
                        data.NotPreferredClients.Add(reader.GetString(1));
                    }
                }
            }

            Console.WriteLine($"   Fetched data for {caregiverData.Count} caregivers");
            return caregiverData;
        }

        // Simplified: Fetch data for a single caregiver
        // Time Complexity: O(U + PR) where:
        //   - U is the number of unavailability periods for the caregiver
        //   - PR is the number of preference records for the caregiver
        //   - Three sequential database queries: O(1) + O(U) + O(PR)
        // Space Complexity: O(U + PR) - Stores single caregiver data with all related records
        public static CaregiverData? FetchSingleCaregiverData(NpgsqlConnection conn, int caregiverId)
        {
            CaregiverData? caregiverData = null;

            // Fetch basic caregiver info with constraints
            string caregiverSql = @"
                SELECT 
                    c.caregiver_id, 
                    c.caregiver_name, 
                    c.home_location,
                    COALESCE(cc.max_daily_hours, 16) as max_daily_hours, 
                    COALESCE(cc.max_weekly_hours, 60) as max_weekly_hours,
                    cc.max_distance_miles,
                    cc.license_expiry,
                    cc.insurance_expiry,
                    cc.certification_expiry
                FROM caregiver c
                LEFT JOIN caregiver_constraints cc ON c.caregiver_id = cc.caregiver_id AND cc.is_active = TRUE
                WHERE c.caregiver_id = @caregiver_id;
            ";

            using (var cmd = new NpgsqlCommand(caregiverSql, conn))
            {
                cmd.Parameters.AddWithValue("@caregiver_id", caregiverId);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    caregiverData = new CaregiverData
                    {
                        CaregiverId = reader.GetInt32(0),
                        CaregiverName = reader.GetString(1),
                        HomeLocation = reader.IsDBNull(2) ? "" : reader.GetString(2),
                        MaxDailyHours = reader.IsDBNull(3) ? 16 : reader.GetInt32(3),
                        MaxWeeklyHours = reader.IsDBNull(4) ? 60 : reader.GetInt32(4),
                        MaxDistanceMiles = reader.IsDBNull(5) ? null : reader.GetDouble(5),
                        LicenseExpiry = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                        InsuranceExpiry = reader.IsDBNull(7) ? null : reader.GetDateTime(7),
                        CertificationExpiry = reader.IsDBNull(8) ? null : reader.GetDateTime(8)
                    };
                }
            }

            if (caregiverData == null)
                return null;

            // Fetch unavailability periods
            string unavailabilitySql = @"
                SELECT start_date, end_date, start_time, end_time, reason
                FROM caregiver_unavailability
                WHERE caregiver_id = @caregiver_id;
            ";

            using (var cmd = new NpgsqlCommand(unavailabilitySql, conn))
            {
                cmd.Parameters.AddWithValue("@caregiver_id", caregiverId);

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    caregiverData.UnavailablePeriods.Add(new UnavailabilityPeriod
                    {
                        StartDate = reader.GetDateTime(0),
                        EndDate = reader.GetDateTime(1),
                        StartTime = reader.IsDBNull(2) ? null : reader.GetTimeSpan(2),
                        EndTime = reader.IsDBNull(3) ? null : reader.GetTimeSpan(3),
                        Reason = reader.IsDBNull(4) ? "" : reader.GetString(4)
                    });
                }
            }

            // Fetch client preferences (not preferred clients)
            string preferencesSql = @"
                SELECT c.client_name
                FROM caregiver_client_preferences cp
                JOIN client c ON cp.client_id = c.client_id
                WHERE cp.caregiver_id = @caregiver_id AND cp.preference_type = 'NOT_PREFERRED';
            ";

            using (var cmd = new NpgsqlCommand(preferencesSql, conn))
            {
                cmd.Parameters.AddWithValue("@caregiver_id", caregiverId);

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    caregiverData.NotPreferredClients.Add(reader.GetString(0));
                }
            }

            Console.WriteLine($"   Fetched data for caregiver: {caregiverData.CaregiverName}");
            return caregiverData;
        }

        // Get caregiver ID by name
        // Time Complexity: O(1) - Direct lookup with index on caregiver_name
        // Space Complexity: O(1) - Returns single ID or null
        public static int? GetCaregiverIdByName(NpgsqlConnection conn, string caregiverName)
        {
            string sql = "SELECT caregiver_id FROM caregiver WHERE LOWER(caregiver_name) = LOWER(@name)";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@name", caregiverName);

            var result = cmd.ExecuteScalar();
            return result != null ? Convert.ToInt32(result) : null;
        }

        // ========================================
        // CLIENT DATA
        // ========================================

        // Get client ID by name
        // Time Complexity: O(1) - Direct lookup with index on client_name
        // Space Complexity: O(1) - Returns single ID or null
        public static int? GetClientIdByName(NpgsqlConnection conn, string clientName)
        {
            string sql = "SELECT client_id FROM client WHERE LOWER(client_name) = LOWER(@name)";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@name", clientName);

            var result = cmd.ExecuteScalar();
            return result != null ? Convert.ToInt32(result) : null;
        }

        // Get client names for schedules
        // Time Complexity: O(S) where S is the number of schedule IDs
        //   - Database query with JOIN and WHERE: O(S) with proper indexes
        // Space Complexity: O(S) - Stores mapping for all schedule IDs
        public static Dictionary<int, string> GetClientNamesForSchedules(
            NpgsqlConnection conn,
            List<int> scheduleIds)
        {
            var clientMap = new Dictionary<int, string>();

            if (!scheduleIds.Any()) return clientMap;

            string sql = @"
                SELECT s.schedule_id, c.client_name
                FROM schedule s
                JOIN client c ON s.client_id = c.client_id
                WHERE s.schedule_id = ANY(@schedule_ids);
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@schedule_ids", scheduleIds.ToArray());

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                clientMap[reader.GetInt32(0)] = reader.GetString(1);
            }

            return clientMap;
        }

        // ========================================
        // SCHEDULE OPERATIONS
        // ========================================

        // Insert schedule and return the ID
        public static int InsertSchedule(NpgsqlConnection conn, NpgsqlTransaction tran, int clientId, 
            DateTime startDate, DateTime endDate, string recurrenceRule)
        {
            string sql = @"
                INSERT INTO schedule (client_id, start_date, end_date, recurrence_rule, created_on, modified_on, is_active)
                VALUES (@client_id, @start_date, @end_date, @recurrence_rule, NOW(), NOW(), true)
                RETURNING schedule_id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@client_id", clientId);
            cmd.Parameters.AddWithValue("@start_date", startDate);
            cmd.Parameters.AddWithValue("@end_date", endDate);
            cmd.Parameters.AddWithValue("@recurrence_rule", recurrenceRule);

            var result = cmd.ExecuteScalar();
            return Convert.ToInt32(result!);
        }

        // Update schedule dates
        public static void UpdateScheduleDates(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId,
            DateTime startDate, DateTime endDate)
        {
            string sql = @"
                UPDATE schedule 
                SET start_date = @start_date, end_date = @end_date, modified_on = NOW() 
                WHERE schedule_id = @id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@id", scheduleId);
            cmd.Parameters.AddWithValue("@start_date", startDate);
            cmd.Parameters.AddWithValue("@end_date", endDate);
            cmd.ExecuteNonQuery();
        }

        // Mark schedule as inactive
        public static void MarkScheduleInactive(NpgsqlConnection conn, int scheduleId, string reason)
        {
            string sql = @"
                UPDATE schedule 
                SET is_active = false, 
                    modified_on = NOW()
                WHERE schedule_id = @schedule_id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
            cmd.ExecuteNonQuery();
            
            Console.WriteLine($"   Deactivated schedule {scheduleId}. Reason: {reason}");
        }

        // Recover inactive schedule
        public static void RecoverSchedule(NpgsqlConnection conn, int scheduleId)
        {
            string sql = @"
                UPDATE schedule 
                SET is_active = true, modified_on = NOW()
                WHERE schedule_id = @schedule_id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
            cmd.ExecuteNonQuery();
        }

        // Get inactive schedules
        public static List<ScheduleInfo> GetInactiveSchedules(NpgsqlConnection conn)
        {
            var schedules = new List<ScheduleInfo>();

            string sql = @"
                SELECT s.schedule_id, cg.caregiver_name, c.client_name, 
                       s.start_date, s.end_date, sp.start_time, sp.end_time,
                       sp.recurrence_rule, sp.service_type
                FROM schedule s
                JOIN client c ON s.client_id = c.client_id
                LEFT JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
                LEFT JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE s.is_active = false
                ORDER BY s.schedule_id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                schedules.Add(new ScheduleInfo
                {
                    ScheduleId = reader.GetInt32(0),
                    CaregiverName = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    ClientName = reader.GetString(2),
                    StartDate = reader.GetDateTime(3),
                    EndDate = reader.GetDateTime(4),
                    StartTime = reader.IsDBNull(5) ? TimeSpan.Zero : reader.GetTimeSpan(5),
                    EndTime = reader.IsDBNull(6) ? TimeSpan.Zero : reader.GetTimeSpan(6),
                    RecurrenceRule = reader.IsDBNull(7) ? "" : reader.GetString(7),
                    ServiceType = reader.IsDBNull(8) ? null : reader.GetString(8)
                });
            }

            return schedules;
        }

        // ========================================
        // SCHEDULE PATTERN OPERATIONS
        // ========================================

        // Insert schedule pattern
        public static void InsertSchedulePattern(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId,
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

        // Delete schedule patterns
        public static void DeleteSchedulePatterns(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId)
        {
            string sql = @"DELETE FROM schedule_pattern WHERE schedule_id = @id;";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@id", scheduleId);
            cmd.ExecuteNonQuery();
        }

        // ========================================
        // SCHEDULE EXCEPTIONS (DELETED OCCURRENCES)
        // ========================================
        // Note: schedule_exception table needs to be created in database
        // Table structure should be:
        // CREATE TABLE IF NOT EXISTS schedule_exception (
        //     exception_id SERIAL PRIMARY KEY,
        //     schedule_id INTEGER NOT NULL REFERENCES schedule(schedule_id) ON DELETE CASCADE,
        //     exception_date DATE NOT NULL,
        //     reason TEXT,
        //     created_on TIMESTAMP DEFAULT NOW(),
        //     UNIQUE(schedule_id, exception_date)
        // );

        // Fetch excluded dates (exceptions only - returns empty for now until table is created)
        // Time Complexity: O(E) where E is the number of exceptions in the date range
        //   - Database query with WHERE conditions: O(E) with proper indexes
        // Space Complexity: O(E) - Stores all excluded dates as dictionary keys
        public static Dictionary<(int scheduleId, DateTime date), bool> FetchExcludedDates(
            NpgsqlConnection conn,
            List<int> scheduleIds,
            DateTime rangeStart,
            DateTime rangeEnd)
        {
            var excludedDates = new Dictionary<(int, DateTime), bool>();

            if (!scheduleIds.Any()) return excludedDates;

            // TODO: Uncomment when schedule_exception table is created
            /*
            string exceptionsSql = @"
                SELECT schedule_id, exception_date
                FROM schedule_exception
                WHERE schedule_id = ANY(@schedule_ids)
                  AND exception_date >= @range_start
                  AND exception_date <= @range_end;
            ";

            try
            {
                using var cmd = new NpgsqlCommand(exceptionsSql, conn);
                cmd.Parameters.AddWithValue("@schedule_ids", scheduleIds.ToArray());
                cmd.Parameters.AddWithValue("@range_start", rangeStart);
                cmd.Parameters.AddWithValue("@range_end", rangeEnd);

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var scheduleId = reader.GetInt32(0);
                    var exceptionDate = reader.GetDateTime(1);
                    excludedDates[(scheduleId, exceptionDate)] = true;
                }
            }
            catch (Npgsql.PostgresException)
            {
                // Table doesn't exist yet, return empty dictionary
            }
            */

            return excludedDates;
        }

        // Insert schedule exception (deleted occurrence)
        public static void InsertScheduleException(NpgsqlConnection conn, NpgsqlTransaction tran, 
            int scheduleId, DateTime exceptionDate, string reason)
        {
            // TODO: Uncomment when schedule_exception table is created
            /*
            string sql = @"
                INSERT INTO schedule_exception (schedule_id, exception_date, reason, created_on)
                VALUES (@schedule_id, @exception_date, @reason, NOW())
                ON CONFLICT (schedule_id, exception_date) 
                DO UPDATE SET reason = @reason, created_on = NOW();
            ";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
            cmd.Parameters.AddWithValue("@exception_date", exceptionDate);
            cmd.Parameters.AddWithValue("@reason", reason);
            cmd.ExecuteNonQuery();
            */
            Console.WriteLine($"   WARNING: Schedule exception functionality disabled - table not created yet");
        }

        // Get deleted occurrences
        public static List<(int scheduleId, DateTime exceptionDate, string reason)> GetDeletedOccurrences(NpgsqlConnection conn)
        {
            var deletedOccurrences = new List<(int, DateTime, string)>();

            // TODO: Uncomment when schedule_exception table is created
            /*
            string sql = @"
                SELECT se.schedule_id, se.exception_date, se.reason
                FROM schedule_exception se
                JOIN schedule s ON se.schedule_id = s.schedule_id
                ORDER BY se.schedule_id, se.exception_date;
            ";

            try
            {
                using var cmd = new NpgsqlCommand(sql, conn);
                using var reader = cmd.ExecuteReader();

                while (reader.Read())
                {
                    deletedOccurrences.Add((
                        reader.GetInt32(0),
                        reader.GetDateTime(1),
                        reader.IsDBNull(2) ? "" : reader.GetString(2)
                    ));
                }
            }
            catch (Npgsql.PostgresException)
            {
                // Table doesn't exist yet
            }
            */

            return deletedOccurrences;
        }

        // Recover deleted occurrences
        public static void RecoverDeletedOccurrences(NpgsqlConnection conn, int scheduleId, List<DateTime> dates)
        {
            // TODO: Uncomment when schedule_exception table is created
            /*
            string sql = @"
                DELETE FROM schedule_exception
                WHERE schedule_id = @schedule_id AND exception_date = @exception_date;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            foreach (var date in dates)
            {
                cmd.Parameters.Clear();
                cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
                cmd.Parameters.AddWithValue("@exception_date", date);
                cmd.ExecuteNonQuery();
            }
            */
            Console.WriteLine($"   WARNING: Schedule exception recovery disabled - table not created yet");
        }
    }
}
