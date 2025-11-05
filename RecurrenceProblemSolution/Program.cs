using System;
using Npgsql;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;

class Program
{
    // ========================================
    // CONFIGURATION CONSTANTS
    // ========================================

    // Week start day configuration (0 = Sunday, 1 = Monday, 2 = Tuesday, etc.)
    public static DayOfWeek WEEK_START_DAY = DayOfWeek.Wednesday;


    // Weekly threshold for pattern fetching (days before/after)
    public const int WEEKLY_THRESHOLD_DAYS = 7;

    // ========================================
    // PERFORMANCE MONITORING FOR CONFLICT DETECTION
    // ========================================
    public class PerformanceMetrics
    {
        public long ExecutionTimeMs { get; set; }
        public long MemoryUsedBytes { get; set; }
        public int TotalOccurrencesChecked { get; set; }
        public int ConflictsFound { get; set; }
        public string PhaseDescription { get; set; } = string.Empty;

        public void PrintMetrics()
        {
            Console.WriteLine($"📊 Performance Metrics - {PhaseDescription}:");
            Console.WriteLine($"   ⏱️  Execution Time: {ExecutionTimeMs:N0} ms");
            Console.WriteLine($"   💾 Memory Used: {MemoryUsedBytes / 1024.0:N1} KB");
            Console.WriteLine($"   🔍 Occurrences Checked: {TotalOccurrencesChecked:N0}");
            Console.WriteLine($"   ⚠️  Conflicts Found: {ConflictsFound:N0}");
            Console.WriteLine($"   📈 Performance: {(TotalOccurrencesChecked > 0 ? TotalOccurrencesChecked / (double)ExecutionTimeMs * 1000 : 0):N0} occurrences/sec");
            Console.WriteLine();

            // Add to session tracking
            PerformanceTracker.AddMetrics(this);
        }
    }

    // SESSION-WIDE PERFORMANCE TRACKING
    public static class PerformanceTracker
    {
        public static List<PerformanceMetrics> SessionMetrics = new List<PerformanceMetrics>();

        public static void AddMetrics(PerformanceMetrics metrics)
        {
            SessionMetrics.Add(metrics);
        }

        public static void PrintSessionSummary()
        {
            if (!SessionMetrics.Any()) return;

            Console.WriteLine("\n" + new string('=', 70));
            Console.WriteLine("📈 SESSION PERFORMANCE SUMMARY");
            Console.WriteLine(new string('=', 70));

            var totalTime = SessionMetrics.Sum(m => m.ExecutionTimeMs);
            var totalMemory = SessionMetrics.Sum(m => m.MemoryUsedBytes);
            var totalOccurrences = SessionMetrics.Sum(m => m.TotalOccurrencesChecked);
            var totalConflicts = SessionMetrics.Sum(m => m.ConflictsFound);

            Console.WriteLine($"🔢 Total Operations: {SessionMetrics.Count}");
            Console.WriteLine($"⏱️  Total Time: {totalTime:N0} ms ({totalTime / 1000.0:F2} seconds)");
            Console.WriteLine($"💾 Total Memory: {totalMemory / 1024.0:N1} KB");
            Console.WriteLine($"🔍 Total Occurrences Processed: {totalOccurrences:N0}");
            Console.WriteLine($"⚠️  Total Conflicts Found: {totalConflicts:N0}");
            Console.WriteLine($"📊 Overall Rate: {(totalOccurrences > 0 ? totalOccurrences / (double)totalTime * 1000 : 0):N0} occurrences/sec");

            Console.WriteLine("\n📋 Operation Breakdown:");
            foreach (var group in SessionMetrics.GroupBy(m => m.PhaseDescription))
            {
                var groupTime = group.Sum(m => m.ExecutionTimeMs);
                var groupOccurrences = group.Sum(m => m.TotalOccurrencesChecked);
                var groupConflicts = group.Sum(m => m.ConflictsFound);
                Console.WriteLine($"   {group.Key}: {group.Count()} ops, {groupTime:N0}ms, {groupOccurrences:N0} occurrences, {groupConflicts:N0} conflicts");
            }

            Console.WriteLine(new string('=', 70));
        }
    }

    // ========================================
    // SIMPLIFIED CONFLICT DETECTION DATA STRUCTURES
    // ========================================

    // Step 1: Pattern data from database with extended date range
    public class PatternData
    {
        public int PatternId { get; set; }
        public int ScheduleId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public int CaregiverId { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
        public string RecurrenceRule { get; set; } = string.Empty;
        public string? ServiceType { get; set; }
    }

    // Step 2: Caregiver constraints and preferences
    public class CaregiverData
    {
        public int CaregiverId { get; set; }
        public string CaregiverName { get; set; } = string.Empty;

        // Compliance data
        public DateTime? LicenseExpiry { get; set; }
        public DateTime? InsuranceExpiry { get; set; }
        public DateTime? CertificationExpiry { get; set; }

        // Preferences
        public List<string> NotPreferredClients { get; set; } = new();

        // Unavailability periods
        public List<UnavailabilityPeriod> UnavailablePeriods { get; set; } = new();

        // Hour limits
        public int MaxDailyHours { get; set; } = 16;
        public int MaxWeeklyHours { get; set; } = 60;

        // Distance limit (optional for future)
        public double? MaxDistanceMiles { get; set; }
    }

    // Step 3: Materialized shift sorted by date and time
    public class MaterializedShift
    {
        public int ScheduleId { get; set; }
        public int PatternId { get; set; }
        public DateTime Date { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public int CaregiverId { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
        public string ClientName { get; set; } = string.Empty;
        public double DurationHours { get; set; }
        public DateTime WeekStartDate { get; set; } // For weekly hour calculation

        // Cumulative hour tracking (calculated during materialization)
        public double CumulativeDailyHours { get; set; }  // Total hours for this caregiver on this day
        public double CumulativeWeeklyHours { get; set; } // Total hours for this caregiver in this week

        public DateTime GetFullStartDateTime() => Date.Add(StartTime);
        public DateTime GetFullEndDateTime() => Date.Add(EndTime);
    }

    // ========================================
    // LEGACY CONFLICT DETECTION SYSTEM DATA STRUCTURES
    // ========================================
    public enum ConflictType
    {
        ScheduleOverlap,
        CaregiverComplianceExpired,
        CaregiverNotPreferred,
        CaregiverNotAvailable,
        ExceedsWeeklyHourLimit,
        ExceedsDailyHourLimit,
        AuthorizationLimitExceeded,
        AdHocAuthorizationLimitExceeded,
        AdHocWeeklyLimitExceeded
    }

    public class ConflictResult
    {
        public ConflictType Type { get; set; }
        public string Description { get; set; } = string.Empty;
        public DateTime? AffectedDate { get; set; }
        public string? CaregiverName { get; set; }
        public string? ClientName { get; set; }
        public string Severity { get; set; } = "Medium"; // High, Medium, Low
    }

    public class UpdateRequest
    {
        public int ScheduleId { get; set; }
        public DateTime OccurrenceDate { get; set; }
        public int UpdateType { get; set; } // 1=ThisOnly, 2=ThisForward, 3=All
        public TimeSpan? NewStartTime { get; set; }
        public TimeSpan? NewEndTime { get; set; }
        public string? NewCaregiverName { get; set; }
        public string? NewServiceType { get; set; }
        public string? NewRecurrenceRule { get; set; }
        public DateTime? EffectiveDate { get; set; }
    }

    public class ScheduleInfo
    {
        public int ScheduleId { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
        public string ClientName { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string RecurrenceRule { get; set; } = string.Empty;
        public string? ServiceType { get; set; }
    }

    public class CaregiverConstraints
    {
        public string CaregiverName { get; set; } = string.Empty;
        public int MaxDailyHours { get; set; } = 16;
        public int MaxWeeklyHours { get; set; } = 60;
        public DateTime? LicenseExpiry { get; set; }
        public DateTime? InsuranceExpiry { get; set; }
        public DateTime? CertificationExpiry { get; set; }
        public List<UnavailabilityPeriod> UnavailablePeriods { get; set; } = new();
        public List<string> NotPreferredClients { get; set; } = new();
    }

    public class UnavailabilityPeriod
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan? StartTime { get; set; }
        public TimeSpan? EndTime { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public class ClientAuthorization
    {
        public string ClientName { get; set; } = string.Empty;
        public int MaxWeeklyHours { get; set; }
        public int MaxDailyHours { get; set; }
        public DateTime AuthorizationStart { get; set; }
        public DateTime AuthorizationEnd { get; set; }
        public int TotalAuthorizedHours { get; set; }
    }

    public class ScheduleOccurrence
    {
        public int ScheduleId { get; set; }
        public string? ClientName { get; set; }
        public string? ClientEmail { get; set; }
        public string? ClientCity { get; set; }
        public string? ClientState { get; set; }

        public string? CaregiverName { get; set; }
        public string? CaregiverEmail { get; set; }
        public string? CaregiverCity { get; set; }
        public string? CaregiverState { get; set; }
        public string? SkillLevel { get; set; }
        public decimal? HourlyRate { get; set; }

        public string? ServiceType { get; set; }
        public DateTime OccurrenceDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string? RecurrenceRule { get; set; }

        public bool? IsAvailable { get; set; }
        public string? ComplianceStatus { get; set; }
    }

    // Conflict Detection Classes
    public class ScheduleConflict
    {
        public string Type { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
        public string ClientName { get; set; } = string.Empty;
        public string Severity { get; set; } = "Medium"; // Low, Medium, High, Critical
    }

    public class NewScheduleRequest
    {
        public string ClientName { get; set; } = string.Empty;
        public string CaregiverName { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string RecurrenceRule { get; set; } = string.Empty;
        public string? ServiceType { get; set; }
    }

    // Deletion strategy classes
    public enum DeletionStrategyType
    {
        ExceptionList,    // Use schedule_exceptions table
        SplitPattern      // Split into multiple patterns
    }

    public class PatternSplitInfo
    {
        public DateTime RangeStart { get; set; }
        public DateTime RangeEnd { get; set; }
        public string RecurrenceRule { get; set; } = string.Empty;
    }

    public class DeletionStrategy
    {
        public DeletionStrategyType StrategyType { get; set; }
        public string StrategyName { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public List<PatternSplitInfo>? SplitPoints { get; set; }
    }

    public class BatchScheduleInfo
    {
        public List<ScheduleInfo> NearbySchedules { get; set; } = new();
        public CaregiverConstraints CaregiverConstraints { get; set; } = new();
        public List<ClientAuthorization> ClientAuthorizations { get; set; } = new();
        public DateTime WindowStart { get; set; }
        public DateTime WindowEnd { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
    }

    static void Main()
    {
        var connString = "Host=localhost;Username=postgres;Password=Ninjah2r@123;Database=SimAvn";
        using var conn = new NpgsqlConnection(connString);

        try
        {
            conn.Open();
            Console.WriteLine("✅ Database connection successful!");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Database connection failed: {ex.Message}");
            Console.WriteLine("⚠️ Running in demo mode without database...");
            // Continue execution for debugging purposes
        }

        while (true)
        {
            Console.WriteLine("Select operation: (1) Insert  (2) Update  (3) Delete  (4) View  (5) Debug Test  (6) Performance Summary");
            Console.Write("Enter choice: ");
            var choice = Console.ReadLine();

            switch (choice)
            {
                case "1":
                    if (conn.State == System.Data.ConnectionState.Open)
                        InsertScheduleFlow(conn);
                    else
                        TestInsertScheduleFlow();
                    break;
                case "2":
                    if (conn.State == System.Data.ConnectionState.Open)
                        UpdateScheduleFlow(conn);
                    else
                        Console.WriteLine("❌ Database connection required for updates");
                    break;
                case "3":
                    if (conn.State == System.Data.ConnectionState.Open)
                        DeleteScheduleFlow(conn);
                    else
                        Console.WriteLine("❌ Database connection required for deletions");
                    break;
                case "4":
                    if (conn.State == System.Data.ConnectionState.Open)
                        ViewScheduleByCaregiverName(conn);
                    else
                        Console.WriteLine("❌ Database connection required for viewing");
                    break;
                case "5":
                    DebugTestMethod();
                    break;
                case "6":
                    PerformanceTracker.PrintSessionSummary();
                    break;
                default:
                    Console.WriteLine("❌ Invalid choice. Exiting...");
                    return;
            }
        }
    }


    // INSERT FLOW
    static void InsertScheduleFlow(NpgsqlConnection conn)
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
        int? newCaregiverId = GetCaregiverIdByName(conn, newSchedule.CaregiverName);
        if (!newCaregiverId.HasValue)
        {
            Console.WriteLine($"❌ Caregiver '{newSchedule.CaregiverName}' not found in database");
            return;
        }

        // First, fetch patterns with threshold, filtering by the new caregiver to check their existing schedules
        var patterns = SimplifiedConflictDetector.FetchPatternsWithThreshold(
            conn,
            newSchedule.StartDate,
            newSchedule.EndDate,
            excludeScheduleId: null,
            filterCaregiverId: newCaregiverId.Value
        );

        // Fetch caregiver data, including the new caregiver
        var caregiverIds = patterns.Select(p => p.CaregiverId).Distinct().ToList();
        caregiverIds.Add(newCaregiverId.Value); // Ensure new caregiver is included
        var caregiverData = SimplifiedConflictDetector.FetchCaregiverData(conn, caregiverIds);
        // Now use MaterializeAndDetectConflicts to get existing conflicts
        var (shifts, existingConflicts) = SimplifiedConflictDetector.MaterializeAndDetectConflicts(
            conn,
            patterns,
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData
        );
        // For the new schedule, check overlaps and other conflicts with existing shifts
        List<DateTime> newTaskOccurrenceDates;
        var newConflicts = SimplifiedConflictDetector.CheckNewTaskOverlaps(
            shifts,
            newSchedule.StartDate,
            newSchedule.EndDate,
            newCaregiverId.Value,
            newSchedule.StartTime,
            newSchedule.EndTime,
            newSchedule.RecurrenceRule,
            out newTaskOccurrenceDates
        );
        // Additional checks for new task on specific dates
        var additionalConflicts = new List<ConflictResult>();
        if (newTaskOccurrenceDates != null && newTaskOccurrenceDates.Any())
        {
            Console.WriteLine($" 📅 Checking new task compliance on {newTaskOccurrenceDates.Count} occurrence dates");
            // Get caregiver data for new task
            if (caregiverData.TryGetValue(newCaregiverId.Value, out var newTaskCaregiver))
            {
                var newTaskDurationHours = (newSchedule.EndTime - newSchedule.StartTime).TotalHours;
                // Check compliance/availability/limits for new task dates
                foreach (var date in newTaskOccurrenceDates)
                {
                    // Compliance check
                    DateTime? earliestExpiry = null;
                    string? expiryType = null;
                    if (newTaskCaregiver.LicenseExpiry.HasValue && date >= newTaskCaregiver.LicenseExpiry.Value)
                    {
                        earliestExpiry = newTaskCaregiver.LicenseExpiry.Value;
                        expiryType = "License";
                    }
                    if (newTaskCaregiver.InsuranceExpiry.HasValue && date >= newTaskCaregiver.InsuranceExpiry.Value)
                    {
                        if (!earliestExpiry.HasValue || newTaskCaregiver.InsuranceExpiry.Value < earliestExpiry.Value)
                        {
                            earliestExpiry = newTaskCaregiver.InsuranceExpiry.Value;
                            expiryType = "Insurance";
                        }
                    }
                    if (newTaskCaregiver.CertificationExpiry.HasValue && date >= newTaskCaregiver.CertificationExpiry.Value)
                    {
                        if (!earliestExpiry.HasValue || newTaskCaregiver.CertificationExpiry.Value < earliestExpiry.Value)
                        {
                            earliestExpiry = newTaskCaregiver.CertificationExpiry.Value;
                            expiryType = "Certification";
                        }
                    }
                    if (earliestExpiry.HasValue && expiryType != null)
                    {
                        additionalConflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.CaregiverComplianceExpired,
                            Description = $"New task: {expiryType} expired on {earliestExpiry.Value:yyyy-MM-dd}",
                            AffectedDate = date,
                            CaregiverName = newTaskCaregiver.CaregiverName,
                            ClientName = newSchedule.ClientName,
                            Severity = "High"
                        });
                    }
                    // Unavailability check
                    foreach (var unavailability in newTaskCaregiver.UnavailablePeriods)
                    {
                        if (date >= unavailability.StartDate && date <= unavailability.EndDate)
                        {
                            bool hasTimeConflict = false;
                            if (unavailability.StartTime.HasValue && unavailability.EndTime.HasValue)
                            {
                                if (newSchedule.StartTime < unavailability.EndTime.Value && newSchedule.EndTime > unavailability.StartTime.Value)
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
                                additionalConflicts.Add(new ConflictResult
                                {
                                    Type = ConflictType.CaregiverNotAvailable,
                                    Description = $"New task: Caregiver unavailable{timeDetail}: {unavailability.Reason}",
                                    AffectedDate = date,
                                    CaregiverName = newTaskCaregiver.CaregiverName,
                                    ClientName = newSchedule.ClientName,
                                    Severity = "High"
                                });
                            }
                        }
                    }
                    // Daily hour limit check
                    var existingDailyHours = shifts
                        .Where(s => s.CaregiverId == newCaregiverId.Value && s.Date.Date == date.Date)
                        .Sum(s => s.DurationHours);
                    var totalDailyHours = existingDailyHours + newTaskDurationHours;
                    if (totalDailyHours > newTaskCaregiver.MaxDailyHours)
                    {
                        additionalConflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.ExceedsDailyHourLimit,
                            Description = $"New task would cause daily hours ({totalDailyHours:F1}h) to exceed limit {newTaskCaregiver.MaxDailyHours}h",
                            AffectedDate = date,
                            CaregiverName = newTaskCaregiver.CaregiverName,
                            ClientName = newSchedule.ClientName,
                            Severity = "High"
                        });
                    }
                    // Weekly hour limit check
                    var weekStart = SimplifiedConflictDetector.GetWeekStartDate(date, Program.WEEK_START_DAY);
                    var weekEnd = weekStart.AddDays(7);
                    var existingWeeklyHours = shifts
                        .Where(s => s.CaregiverId == newCaregiverId.Value && s.Date >= weekStart && s.Date < weekEnd)
                        .Sum(s => s.DurationHours);
                    // Count new task occurrences in this week
                    var newTaskHoursThisWeek = newTaskOccurrenceDates
                        .Where(d => d >= weekStart && d < weekEnd)
                        .Count() * newTaskDurationHours;
                    var totalWeeklyHours = existingWeeklyHours + newTaskHoursThisWeek;
                    if (totalWeeklyHours > newTaskCaregiver.MaxWeeklyHours)
                    {
                        // Only report once per week
                        if (date == newTaskOccurrenceDates.Where(d => d >= weekStart && d < weekEnd).Min())
                        {
                            additionalConflicts.Add(new ConflictResult
                            {
                                Type = ConflictType.ExceedsWeeklyHourLimit,
                                Description = $"New task would cause weekly hours ({totalWeeklyHours:F1}h) to exceed limit {newTaskCaregiver.MaxWeeklyHours}h (week starting {weekStart:yyyy-MM-dd})",
                                AffectedDate = date,
                                CaregiverName = newTaskCaregiver.CaregiverName,
                                ClientName = newSchedule.ClientName,
                                Severity = "High"
                            });
                        }
                    }
                }
            }
        }
        // Combine all conflicts
        var allConflicts = existingConflicts.Concat(newConflicts).Concat(additionalConflicts).ToList();
        // Convert to old format for display compatibility
        var conflicts = allConflicts.Select(c => new ScheduleConflict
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
            int? clientId = GetClientIdByName(conn, clientName);
            if (!clientId.HasValue)
            {
                Console.WriteLine($"❌ Client '{clientName}' not found in database. Please add the client first.");
                return;
            }
            // Get caregiver ID
            int? caregiverId = GetCaregiverIdByName(conn, caregiverName);
            if (!caregiverId.HasValue)
            {
                Console.WriteLine($"❌ Caregiver '{caregiverName}' not found in database. Please add the caregiver first.");
                return;
            }
            int scheduleId = InsertSchedule(conn, tran, clientId.Value, startDate, endDate, recurrenceRule);
            InsertSchedulePatternWithDetails(conn, tran, scheduleId, startDate, endDate, startTime, endTime,
                caregiverId.Value, serviceType, recurrenceRule);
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

    // INSERT FLOW
    //static void InsertScheduleFlow(NpgsqlConnection conn)
    //{
    //    Console.WriteLine("\n=== Insert New Schedule ===");

    //    Console.Write("Enter client name: ");
    //    string clientName = Console.ReadLine()!;

    //    Console.Write("Enter caregiver name: ");
    //    string caregiverName = Console.ReadLine()!;

    //    Console.Write("Enter start date (yyyy-MM-dd): ");
    //    DateTime startDate = DateTime.Parse(Console.ReadLine()!);

    //    Console.Write("Enter end date (yyyy-MM-dd): ");
    //    DateTime endDate = DateTime.Parse(Console.ReadLine()!);

    //    Console.Write("Enter start time (HH:mm): ");
    //    TimeSpan startTime = TimeSpan.Parse(Console.ReadLine()!);

    //    Console.Write("Enter end time (HH:mm): ");
    //    TimeSpan endTime = TimeSpan.Parse(Console.ReadLine()!);

    //    Console.Write("Enter recurrence rule (e.g., '3 1 135'): ");
    //    string recurrenceRule = Console.ReadLine()!;

    //    Console.Write("Enter service type (optional): ");
    //    string? serviceType = Console.ReadLine();
    //    if (string.IsNullOrWhiteSpace(serviceType)) serviceType = null;

    //    // Create new schedule request
    //    var newSchedule = new NewScheduleRequest
    //    {
    //        ClientName = clientName,
    //        CaregiverName = caregiverName,
    //        StartDate = startDate,
    //        EndDate = endDate,
    //        StartTime = startTime,
    //        EndTime = endTime,
    //        RecurrenceRule = recurrenceRule,
    //        ServiceType = serviceType
    //    };

    //    Console.WriteLine("\n🔍 Checking for conflicts...");

    //    // Get caregiver ID for the new schedule
    //    int? newCaregiverId = GetCaregiverIdByName(conn, newSchedule.CaregiverName);
    //    if (!newCaregiverId.HasValue)
    //    {
    //        Console.WriteLine($"❌ Caregiver '{newSchedule.CaregiverName}' not found in database");
    //        return;
    //    }

    //    // Detect conflicts using simplified approach - passing new task details for overlap checking
    //    var conflictResults = SimplifiedConflictDetector.DetectConflictsSimplified(
    //        conn,
    //        newSchedule.StartDate,
    //        newSchedule.EndDate,
    //        newCaregiverId.Value,
    //        excludeScheduleId: null,
    //        newStartTime: newSchedule.StartTime,
    //        newEndTime: newSchedule.EndTime,
    //        newRecurrenceRule: newSchedule.RecurrenceRule
    //    );

    //    // Convert to old format for display compatibility
    //    var conflicts = conflictResults.Select(c => new ScheduleConflict
    //    {
    //        Type = c.Type.ToString(),
    //        Description = c.Description,
    //        Date = c.AffectedDate ?? newSchedule.StartDate,
    //        Severity = c.Severity
    //    }).ToList();

    //    if (conflicts.Any())
    //    {
    //        Console.WriteLine($"\n⚠️  Found {conflicts.Count} potential conflicts:");
    //        Console.WriteLine(new string('=', 60));

    //        // Group conflicts by date for better readability
    //        var conflictsByDate = conflicts.GroupBy(c => c.Date.Date).OrderBy(g => g.Key);

    //        foreach (var dateGroup in conflictsByDate)
    //        {
    //            Console.WriteLine($"\n📅 {dateGroup.Key:yyyy-MM-dd} ({dateGroup.Key.DayOfWeek}):");
    //            foreach (var conflict in dateGroup.OrderBy(c => c.Severity))
    //            {
    //                string severityIcon = conflict.Severity switch
    //                {
    //                    "Critical" => "🔴",
    //                    "High" => "🟠",
    //                    "Medium" => "🟡",
    //                    "Low" => "🟢",
    //                    _ => "⚪"
    //                };
    //                Console.WriteLine($"  {severityIcon} [{conflict.Type}] {conflict.Description}");
    //            }
    //        }

    //        Console.WriteLine(new string('=', 60));
    //        Console.WriteLine("\nOptions:");
    //        Console.WriteLine("1. Ignore conflicts and proceed");
    //        Console.WriteLine("2. Cancel insertion");
    //        Console.Write("\nEnter choice (1-2): ");

    //        string choice = Console.ReadLine() ?? "";

    //        if (choice != "1")
    //        {
    //            Console.WriteLine("❌ Schedule insertion cancelled.");
    //            return;
    //        }

    //        Console.WriteLine("\n⚠️  Proceeding with conflicts ignored...");
    //    }
    //    else
    //    {
    //        Console.WriteLine("✅ No conflicts detected.");
    //    }

    //    // Proceed with insertion
    //    using var tran = conn.BeginTransaction();

    //    try
    //    {
    //        // Get client ID
    //        int? clientId = GetClientIdByName(conn, clientName);
    //        if (!clientId.HasValue)
    //        {
    //            Console.WriteLine($"❌ Client '{clientName}' not found in database. Please add the client first.");
    //            return;
    //        }

    //        // Get caregiver ID  
    //        int? caregiverId = GetCaregiverIdByName(conn, caregiverName);
    //        if (!caregiverId.HasValue)
    //        {
    //            Console.WriteLine($"❌ Caregiver '{caregiverName}' not found in database. Please add the caregiver first.");
    //            return;
    //        }

    //        int scheduleId = InsertSchedule(conn, tran, clientId.Value, startDate, endDate, recurrenceRule);
    //        InsertSchedulePatternWithDetails(conn, tran, scheduleId, startDate, endDate, startTime, endTime,
    //            caregiverId.Value, serviceType, recurrenceRule);
    //        tran.Commit();

    //        Console.WriteLine($"\n✅ Schedule inserted successfully (ID: {scheduleId})");

    //        if (conflicts.Any())
    //        {
    //            Console.WriteLine($"⚠️  Note: {conflicts.Count} conflicts were ignored as requested.");
    //        }
    //    }
    //    catch (Exception ex)
    //    {
    //        tran.Rollback();
    //        Console.WriteLine($"❌ Error: {ex.Message}");
    //    }
    //}

    // UPDATE FLOW
    static void UpdateScheduleFlow(NpgsqlConnection conn)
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

        // Create update request
        var updateRequest = new UpdateRequest
        {
            ScheduleId = scheduleId,
            OccurrenceDate = occurrenceDate,
            UpdateType = updateType,
            NewStartTime = newStartTime,
            NewEndTime = newEndTime,
            NewCaregiverName = newCaregiverName,
            NewServiceType = newServiceType,
            NewRecurrenceRule = newRecurrenceRule,
            EffectiveDate = occurrenceDate
        };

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
        int? checkCaregiverId = GetCaregiverIdByName(conn, caregiverToCheck);

        // Determine new times and recurrence rule (use new if specified, otherwise existing)
        TimeSpan checkStartTime = newStartTime ?? scheduleInfo.StartTime;
        TimeSpan checkEndTime = newEndTime ?? scheduleInfo.EndTime;
        string checkRecurrenceRule = newRecurrenceRule ?? scheduleInfo.RecurrenceRule;

        // Use simplified conflict detector - passing new task details for overlap checking
        var conflicts = SimplifiedConflictDetector.DetectConflictsSimplified(
            conn,
            checkStartDate,
            checkEndDate,
            checkCaregiverId,
            excludeScheduleId: scheduleId,  // Exclude current schedule being updated
            newStartTime: checkStartTime,
            newEndTime: checkEndTime,
            newRecurrenceRule: checkRecurrenceRule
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

    // DELETE FLOW
    static void DeleteScheduleFlow(NpgsqlConnection conn)
    {
        Console.WriteLine("\n=== Delete Schedule ===");
        Console.WriteLine("Choose deletion type:");
        Console.WriteLine("1. Delete entire schedule (mark as inactive)");
        Console.WriteLine("2. Delete specific occurrence(s)");
        Console.WriteLine("3. Delete by date range");
        Console.WriteLine("4. View and recover deleted schedules");
        Console.Write("\nEnter choice (1-4): ");

        string choice = Console.ReadLine() ?? "1";

        switch (choice)
        {
            case "1":
                DeleteEntireSchedule(conn);
                break;
            case "2":
                DeleteSpecificOccurrences(conn);
                break;
            case "3":
                DeleteByDateRange(conn);
                break;
            case "4":
                ViewAndRecoverDeleted(conn);
                break;
            default:
                Console.WriteLine("❌ Invalid choice");
                break;
        }
    }

    // ========================================
    // DELETE METHODS
    // ========================================

    // 1. Delete Entire Schedule (Soft Delete)
    static void DeleteEntireSchedule(NpgsqlConnection conn)
    {
        Console.Write("Enter schedule ID to delete: ");
        if (!int.TryParse(Console.ReadLine(), out int scheduleId))
        {
            Console.WriteLine("❌ Invalid schedule ID");
            return;
        }

        // Show schedule details before deletion
        ShowScheduleDetails(conn, scheduleId);

        Console.Write("\n⚠️  This will mark all patterns as inactive. Continue? (y/N): ");
        if (!Console.ReadLine()?.Equals("y", StringComparison.OrdinalIgnoreCase) ?? true)
        {
            Console.WriteLine("❌ Deletion cancelled");
            return;
        }

        using var tran = conn.BeginTransaction();
        try
        {
            // Mark all patterns as inactive
            string sql = @"
                UPDATE schedule_pattern 
                SET is_active = false, 
                    modified_on = NOW()
                WHERE schedule_id = @id
                RETURNING pattern_id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@id", scheduleId);

            int deletedCount = 0;
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) deletedCount++;
            reader.Close();

            // Update schedule status
            string updateScheduleSql = @"
                UPDATE schedule 
                SET modified_on = NOW()
                WHERE schedule_id = @id;
            ";

            using var updateCmd = new NpgsqlCommand(updateScheduleSql, conn, tran);
            updateCmd.Parameters.AddWithValue("@id", scheduleId);
            updateCmd.ExecuteNonQuery();

            tran.Commit();
            Console.WriteLine($"✅ Successfully marked {deletedCount} pattern(s) as inactive for schedule {scheduleId}");
        }
        catch (Exception ex)
        {
            tran.Rollback();
            Console.WriteLine($"❌ Error deleting schedule: {ex.Message}");
        }
    }

    // 2. Delete Specific Occurrences (Smart deletion strategy)
    static void DeleteSpecificOccurrences(NpgsqlConnection conn)
    {
        Console.Write("Enter schedule ID: ");
        if (!int.TryParse(Console.ReadLine(), out int scheduleId))
        {
            Console.WriteLine("❌ Invalid schedule ID");
            return;
        }

        // Show schedule details
        ShowScheduleDetails(conn, scheduleId);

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

        datesToDelete = datesToDelete.OrderBy(d => d).ToList();

        Console.WriteLine($"\n📋 You are about to delete {datesToDelete.Count} occurrence(s):");
        foreach (var date in datesToDelete)
        {
            Console.WriteLine($"   - {date:yyyy-MM-dd} ({date.DayOfWeek})");
        }

        Console.Write("\nEnter reason for deletion (optional): ");
        string reason = Console.ReadLine() ?? "";

        // 🎯 SMART DELETION STRATEGY
        var strategy = DetermineDeletionStrategy(conn, scheduleId, datesToDelete);

        Console.WriteLine($"\n🔍 Deletion Analysis:");
        Console.WriteLine($"   Strategy: {strategy.StrategyName}");
        Console.WriteLine($"   Reason: {strategy.Reason}");

        if (strategy.StrategyType == DeletionStrategyType.SplitPattern && strategy.SplitPoints != null)
        {
            Console.WriteLine($"   This will create {strategy.SplitPoints.Count + 1} pattern(s):");
            for (int i = 0; i < strategy.SplitPoints.Count + 1; i++)
            {
                if (i < strategy.SplitPoints.Count)
                {
                    var split = strategy.SplitPoints[i];
                    Console.WriteLine($"      Pattern {i + 1}: {split.RangeStart:yyyy-MM-dd} to {split.RangeEnd:yyyy-MM-dd}");
                }
            }
        }

        Console.Write("\nConfirm deletion? (y/N): ");
        if (!Console.ReadLine()?.Equals("y", StringComparison.OrdinalIgnoreCase) ?? true)
        {
            Console.WriteLine("❌ Deletion cancelled");
            return;
        }

        using var tran = conn.BeginTransaction();
        try
        {
            if (strategy.StrategyType == DeletionStrategyType.SplitPattern && strategy.SplitPoints != null)
            {
                // Split pattern approach
                ExecutePatternSplitDeletion(conn, tran, scheduleId, strategy.SplitPoints, reason);
            }
            else
            {
                // Exception list approach
                ExecuteExceptionListDeletion(conn, tran, scheduleId, datesToDelete, reason);
            }

            tran.Commit();
            Console.WriteLine($"✅ Successfully deleted {datesToDelete.Count} occurrence(s) for schedule {scheduleId}");
            Console.WriteLine($"   Method: {strategy.StrategyName}");
        }
        catch (Exception ex)
        {
            tran.Rollback();
            Console.WriteLine($"❌ Error: {ex.Message}");
        }
    }

    // 3. Delete by Date Range
    static void DeleteByDateRange(NpgsqlConnection conn)
    {
        Console.Write("Enter schedule ID: ");
        if (!int.TryParse(Console.ReadLine(), out int scheduleId))
        {
            Console.WriteLine("❌ Invalid schedule ID");
            return;
        }

        ShowScheduleDetails(conn, scheduleId);

        Console.Write("\nEnter start date (yyyy-MM-dd): ");
        if (!DateTime.TryParse(Console.ReadLine(), out DateTime startDate))
        {
            Console.WriteLine("❌ Invalid start date");
            return;
        }

        Console.Write("Enter end date (yyyy-MM-dd): ");
        if (!DateTime.TryParse(Console.ReadLine(), out DateTime endDate))
        {
            Console.WriteLine("❌ Invalid end date");
            return;
        }

        // Preview occurrences in this range
        Console.WriteLine($"\n📋 Previewing occurrences in range {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}...");

        // Get pattern info
        string patternSql = @"
            SELECT pattern_id, start_date, end_date, recurrence_rule
            FROM schedule_pattern
            WHERE schedule_id = @schedule_id
              AND is_active = true;
        ";

        var occurrencesToDelete = new List<DateTime>();

        using (var cmd = new NpgsqlCommand(patternSql, conn))
        {
            cmd.Parameters.AddWithValue("@schedule_id", scheduleId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                DateTime patternStart = reader.GetDateTime(1);
                DateTime patternEnd = reader.GetDateTime(2);
                string rule = reader.GetString(3);

                var allOccurrences = RecurrenceMaterializer.Materialize(patternStart, patternEnd, rule);
                var inRange = allOccurrences.Where(d => d >= startDate && d <= endDate).ToList();
                occurrencesToDelete.AddRange(inRange);
            }
        }

        if (!occurrencesToDelete.Any())
        {
            Console.WriteLine("   No occurrences found in this date range");
            return;
        }

        Console.WriteLine($"   Found {occurrencesToDelete.Count} occurrence(s) to delete:");
        foreach (var date in occurrencesToDelete.OrderBy(d => d).Take(10))
        {
            Console.WriteLine($"      - {date:yyyy-MM-dd} ({date.DayOfWeek})");
        }
        if (occurrencesToDelete.Count > 10)
        {
            Console.WriteLine($"      ... and {occurrencesToDelete.Count - 10} more");
        }

        Console.Write("\nEnter reason for deletion (optional): ");
        string reason = Console.ReadLine() ?? "";

        Console.Write($"\nDelete {occurrencesToDelete.Count} occurrence(s)? (y/N): ");
        if (!Console.ReadLine()?.Equals("y", StringComparison.OrdinalIgnoreCase) ?? true)
        {
            Console.WriteLine("❌ Deletion cancelled");
            return;
        }

        using var tran = conn.BeginTransaction();
        try
        {
            int insertedCount = 0;

            foreach (var date in occurrencesToDelete)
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

                insertedCount += cmd.ExecuteNonQuery();
            }

            tran.Commit();
            Console.WriteLine($"✅ Successfully deleted {insertedCount} occurrence(s) from schedule {scheduleId}");
        }
        catch (Exception ex)
        {
            tran.Rollback();
            Console.WriteLine($"❌ Error: {ex.Message}");
        }
    }

    // 4. View and Recover Deleted Schedules/Occurrences
    static void ViewAndRecoverDeleted(NpgsqlConnection conn)
    {
        Console.WriteLine("\n=== Deleted Items ===");
        Console.WriteLine("1. View deleted schedules (inactive patterns)");
        Console.WriteLine("2. View deleted occurrences (exceptions)");
        Console.WriteLine("3. Recover deleted schedule");
        Console.WriteLine("4. Recover deleted occurrences");
        Console.Write("\nEnter choice (1-4): ");

        string choice = Console.ReadLine() ?? "1";

        switch (choice)
        {
            case "1":
                ViewInactiveSchedules(conn);
                break;
            case "2":
                ViewDeletedOccurrences(conn);
                break;
            case "3":
                RecoverInactiveSchedule(conn);
                break;
            case "4":
                RecoverDeletedOccurrences(conn);
                break;
        }
    }

    static void ViewInactiveSchedules(NpgsqlConnection conn)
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
            Console.WriteLine($"Schedule {reader.GetInt32(0)}: {reader.GetString(1)} → {reader.GetString(2)}");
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

    static void ViewDeletedOccurrences(NpgsqlConnection conn)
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
            Console.WriteLine($"   {reader.GetString(2)} → {reader.GetString(3)}");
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

    static void RecoverInactiveSchedule(NpgsqlConnection conn)
    {
        ViewInactiveSchedules(conn);

        Console.Write("\nEnter schedule ID to recover: ");
        if (!int.TryParse(Console.ReadLine(), out int scheduleId))
        {
            Console.WriteLine("❌ Invalid schedule ID");
            return;
        }

        using var tran = conn.BeginTransaction();
        try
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

            tran.Commit();
            Console.WriteLine($"✅ Recovered {recoveredCount} pattern(s) for schedule {scheduleId}");
        }
        catch (Exception ex)
        {
            tran.Rollback();
            Console.WriteLine($"❌ Error: {ex.Message}");
        }
    }

    static void RecoverDeletedOccurrences(NpgsqlConnection conn)
    {
        Console.Write("Enter schedule ID: ");
        if (!int.TryParse(Console.ReadLine(), out int scheduleId))
        {
            Console.WriteLine("❌ Invalid schedule ID");
            return;
        }

        // Show deleted occurrences for this schedule
        Console.WriteLine($"\n=== Deleted Occurrences for Schedule {scheduleId} ===");

        string viewSql = @"
            SELECT exception_id, occurrence_date, reason, deleted_at
            FROM schedule_exceptions
            WHERE schedule_id = @schedule_id
              AND is_active = true
            ORDER BY occurrence_date;
        ";

        var exceptions = new List<(int id, DateTime date)>();

        using (var cmd = new NpgsqlCommand(viewSql, conn))
        {
            cmd.Parameters.AddWithValue("@schedule_id", scheduleId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                int exceptionId = reader.GetInt32(0);
                DateTime date = reader.GetDateTime(1);
                exceptions.Add((exceptionId, date));

                Console.WriteLine($"{exceptionId}. {date:yyyy-MM-dd} ({date.DayOfWeek})");
                if (!reader.IsDBNull(2))
                    Console.WriteLine($"   Reason: {reader.GetString(2)}");
            }
        }

        if (!exceptions.Any())
        {
            Console.WriteLine("No deleted occurrences found for this schedule");
            return;
        }

        Console.WriteLine("\nRecovery options:");
        Console.WriteLine("1. Recover all deleted occurrences");
        Console.WriteLine("2. Recover specific dates");
        Console.Write("\nEnter choice (1-2): ");

        string choice = Console.ReadLine() ?? "1";

        List<int> exceptionIdsToRecover;

        if (choice == "2")
        {
            Console.WriteLine("Enter dates to recover (comma-separated, yyyy-MM-dd):");
            string input = Console.ReadLine() ?? "";

            var datesToRecover = new List<DateTime>();
            foreach (var dateStr in input.Split(','))
            {
                if (DateTime.TryParse(dateStr.Trim(), out DateTime date))
                {
                    datesToRecover.Add(date.Date);
                }
            }

            exceptionIdsToRecover = exceptions
                .Where(e => datesToRecover.Contains(e.date))
                .Select(e => e.id)
                .ToList();
        }
        else
        {
            exceptionIdsToRecover = exceptions.Select(e => e.id).ToList();
        }

        if (!exceptionIdsToRecover.Any())
        {
            Console.WriteLine("❌ No valid occurrences selected");
            return;
        }

        using var tran = conn.BeginTransaction();
        try
        {
            string sql = @"
                UPDATE schedule_exceptions
                SET is_active = false
                WHERE exception_id = ANY(@exception_ids);
            ";

            using var cmd = new NpgsqlCommand(sql, conn, tran);
            cmd.Parameters.AddWithValue("@exception_ids", exceptionIdsToRecover.ToArray());

            int recoveredCount = cmd.ExecuteNonQuery();

            tran.Commit();
            Console.WriteLine($"✅ Recovered {recoveredCount} occurrence(s) for schedule {scheduleId}");
        }
        catch (Exception ex)
        {
            tran.Rollback();
            Console.WriteLine($"❌ Error: {ex.Message}");
        }
    }

    // ========================================
    // SMART DELETION STRATEGY METHODS
    // ========================================

    static DeletionStrategy DetermineDeletionStrategy(NpgsqlConnection conn, int scheduleId, List<DateTime> datesToDelete)
    {
        // Get pattern info
        var patternInfo = GetPatternInfo(conn, scheduleId);
        if (patternInfo == null)
        {
            return new DeletionStrategy
            {
                StrategyType = DeletionStrategyType.ExceptionList,
                StrategyName = "Exception List",
                Reason = "Could not retrieve pattern information"
            };
        }

        // Materialize all occurrences
        var allOccurrences = RecurrenceMaterializer.Materialize(
            patternInfo.Value.StartDate,
            patternInfo.Value.EndDate,
            patternInfo.Value.RecurrenceRule
        ).OrderBy(d => d).ToList();

        int totalOccurrences = allOccurrences.Count;
        int deletionCount = datesToDelete.Count;

        // STRATEGY 1: Few deletions (< 5) → Split into patterns
        if (deletionCount < 5 && deletionCount < totalOccurrences * 0.2)
        {
            // Check if deletions create a clear split pattern
            var splits = CalculatePatternSplits(allOccurrences, datesToDelete, patternInfo.Value.RecurrenceRule);

            if (splits != null && splits.Count <= 5) // Don't create too many patterns
            {
                return new DeletionStrategy
                {
                    StrategyType = DeletionStrategyType.SplitPattern,
                    StrategyName = "Pattern Splitting",
                    Reason = $"Few deletions ({deletionCount}) creating {splits.Count} clean pattern segments",
                    SplitPoints = splits
                };
            }
        }

        // STRATEGY 2: Contiguous range → Split into before/after
        if (IsContiguousRange(datesToDelete, allOccurrences))
        {
            var splits = CreateBeforeAfterSplit(allOccurrences, datesToDelete, patternInfo.Value.RecurrenceRule);

            if (splits != null && splits.Count <= 2)
            {
                return new DeletionStrategy
                {
                    StrategyType = DeletionStrategyType.SplitPattern,
                    StrategyName = "Before/After Split",
                    Reason = $"Contiguous range deletion - splitting into {splits.Count} pattern(s)",
                    SplitPoints = splits
                };
            }
        }

        // STRATEGY 3: Many deletions or irregular → Use exception list
        return new DeletionStrategy
        {
            StrategyType = DeletionStrategyType.ExceptionList,
            StrategyName = "Exception List",
            Reason = deletionCount >= 5
                ? $"Many deletions ({deletionCount}) - exception list more efficient"
                : $"Irregular deletion pattern - exception list more appropriate"
        };
    }

    static (DateTime StartDate, DateTime EndDate, string RecurrenceRule, int PatternId, TimeSpan StartTime, TimeSpan EndTime, int CaregiverId, string? ServiceType)?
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

    static List<PatternSplitInfo>? CalculatePatternSplits(List<DateTime> allOccurrences, List<DateTime> datesToDelete, string recurrenceRule)
    {
        var splits = new List<PatternSplitInfo>();
        var deleteSet = datesToDelete.ToHashSet();

        DateTime? currentRangeStart = null;

        foreach (var occurrence in allOccurrences)
        {
            if (deleteSet.Contains(occurrence))
            {
                // This date is being deleted - close current range if exists
                if (currentRangeStart.HasValue)
                {
                    var prevDate = allOccurrences.Where(d => d < occurrence).LastOrDefault();
                    if (prevDate != default && prevDate >= currentRangeStart.Value)
                    {
                        splits.Add(new PatternSplitInfo
                        {
                            RangeStart = currentRangeStart.Value,
                            RangeEnd = prevDate,
                            RecurrenceRule = recurrenceRule
                        });
                    }
                    currentRangeStart = null;
                }
            }
            else
            {
                // This date is kept - start or continue range
                if (!currentRangeStart.HasValue)
                {
                    currentRangeStart = occurrence;
                }
            }
        }

        // Close final range
        if (currentRangeStart.HasValue)
        {
            splits.Add(new PatternSplitInfo
            {
                RangeStart = currentRangeStart.Value,
                RangeEnd = allOccurrences.Last(),
                RecurrenceRule = recurrenceRule
            });
        }

        return splits.Any() ? splits : null;
    }

    static bool IsContiguousRange(List<DateTime> datesToDelete, List<DateTime> allOccurrences)
    {
        if (datesToDelete.Count <= 1) return true;

        var sorted = datesToDelete.OrderBy(d => d).ToList();
        var allSet = allOccurrences.ToHashSet();

        // Check if all dates between first and last are also being deleted
        var first = sorted.First();
        var last = sorted.Last();

        var expectedDates = allOccurrences.Where(d => d >= first && d <= last).ToList();

        return expectedDates.Count == sorted.Count && expectedDates.SequenceEqual(sorted);
    }

    static List<PatternSplitInfo>? CreateBeforeAfterSplit(List<DateTime> allOccurrences, List<DateTime> datesToDelete, string recurrenceRule)
    {
        var splits = new List<PatternSplitInfo>();
        var firstDelete = datesToDelete.Min();
        var lastDelete = datesToDelete.Max();

        var beforeDates = allOccurrences.Where(d => d < firstDelete).ToList();
        var afterDates = allOccurrences.Where(d => d > lastDelete).ToList();

        if (beforeDates.Any())
        {
            splits.Add(new PatternSplitInfo
            {
                RangeStart = beforeDates.First(),
                RangeEnd = beforeDates.Last(),
                RecurrenceRule = recurrenceRule
            });
        }

        if (afterDates.Any())
        {
            splits.Add(new PatternSplitInfo
            {
                RangeStart = afterDates.First(),
                RangeEnd = afterDates.Last(),
                RecurrenceRule = recurrenceRule
            });
        }

        return splits.Any() ? splits : null;
    }

    static void ExecutePatternSplitDeletion(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId, List<PatternSplitInfo> splits, string reason)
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

        Console.WriteLine($"   📦 Created {splits.Count} new pattern(s) from split");
    }

    static void ExecuteExceptionListDeletion(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId, List<DateTime> datesToDelete, string reason)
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

        Console.WriteLine($"   📝 Added {datesToDelete.Count} exception(s) to schedule_exceptions table");
    }

    // Helper: Show schedule details before deletion
    static void ShowScheduleDetails(NpgsqlConnection conn, int scheduleId)
    {
        string sql = @"
            SELECT s.schedule_id, c.client_name, cg.caregiver_name,
                   sp.start_date, sp.end_date, sp.recurrence_rule,
                   sp.start_time, sp.end_time, sp.pattern_id
            FROM schedule s
            JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
            JOIN client c ON s.client_id = c.client_id
            JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
            WHERE s.schedule_id = @id
              AND sp.is_active = true;
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);

        using var reader = cmd.ExecuteReader();

        Console.WriteLine($"\n📋 Schedule {scheduleId} Details:");
        int patternCount = 0;

        while (reader.Read())
        {
            patternCount++;
            if (patternCount == 1)
            {
                Console.WriteLine($"   Client: {reader.GetString(1)}");
                Console.WriteLine($"   Caregiver: {reader.GetString(2)}");
            }

            Console.WriteLine($"\n   Pattern {reader.GetInt32(8)}:");
            Console.WriteLine($"      Period: {reader.GetDateTime(3):yyyy-MM-dd} to {reader.GetDateTime(4):yyyy-MM-dd}");
            Console.WriteLine($"      Time: {reader.GetTimeSpan(6):hh\\:mm} - {reader.GetTimeSpan(7):hh\\:mm}");
            Console.WriteLine($"      Rule: {reader.GetString(5)}");

            // Show sample occurrences
            var occurrences = RecurrenceMaterializer.Materialize(
                reader.GetDateTime(3),
                reader.GetDateTime(4),
                reader.GetString(5)
            );

            Console.WriteLine($"      Total occurrences: {occurrences.Count}");
            if (occurrences.Any())
            {
                Console.WriteLine($"      First: {occurrences.First():yyyy-MM-dd}, Last: {occurrences.Last():yyyy-MM-dd}");
            }
        }

        if (patternCount == 0)
        {
            Console.WriteLine("   ⚠️  Schedule not found or already inactive");
        }
    }


    // VIEW FLOW (by caregiver name)

    public static void ViewScheduleByCaregiverName(NpgsqlConnection conn)
    {
        Console.Write("\nEnter caregiver name: ");
        string caregiver = Console.ReadLine() ?? string.Empty;

        string sql = @"
    SELECT DISTINCT
        s.schedule_id,
        c.client_name,
        c.email AS client_email,
        c.city AS client_city,
        c.state AS client_state,

        p.recurrence_rule,
        p.start_time,
        p.end_time,
        p.start_date AS pattern_start_date,
        p.end_date AS pattern_end_date,
        cg.caregiver_name,
        p.service_type,

        cg.email AS caregiver_email,
        cg.city AS caregiver_city,
        cg.state AS caregiver_state,
        cg.skill_level,
        cg.hourly_rate,

        s.start_date,
        s.end_date
    FROM schedule s
    JOIN schedule_pattern p ON s.schedule_id = p.schedule_id
    JOIN client c ON s.client_id = c.client_id
    JOIN caregiver cg ON p.caregiver_id = cg.caregiver_id
    WHERE cg.caregiver_name = @caregiver_name
      AND p.is_active = true
    ORDER BY p.start_date, s.schedule_id;
";

        var materializedList = new List<ScheduleOccurrence>();

        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@caregiver_name", caregiver);

        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            int scheduleId = reader.GetInt32(reader.GetOrdinal("schedule_id"));
            string clientName = reader.IsDBNull(reader.GetOrdinal("client_name")) ? string.Empty : reader.GetString(reader.GetOrdinal("client_name"));
            string caregiverName = reader.IsDBNull(reader.GetOrdinal("caregiver_name")) ? string.Empty : reader.GetString(reader.GetOrdinal("caregiver_name"));
            string rule = reader.IsDBNull(reader.GetOrdinal("recurrence_rule")) ? string.Empty : reader.GetString(reader.GetOrdinal("recurrence_rule"));
            DateTime patternStartDate = reader.GetDateTime(reader.GetOrdinal("pattern_start_date"));
            DateTime patternEndDate = reader.GetDateTime(reader.GetOrdinal("pattern_end_date"));
            TimeSpan startTime = reader.IsDBNull(reader.GetOrdinal("start_time")) ? TimeSpan.Zero : reader.GetTimeSpan(reader.GetOrdinal("start_time"));
            TimeSpan endTime = reader.IsDBNull(reader.GetOrdinal("end_time")) ? TimeSpan.Zero : reader.GetTimeSpan(reader.GetOrdinal("end_time"));

            // Materialize recurrence pattern using PATTERN dates, not schedule dates
            var dates = RecurrenceMaterializer.Materialize(patternStartDate, patternEndDate, rule);

            // Debug information for large result sets
            if (dates.Count > 1000)
            {
                Console.WriteLine($"⚠️  WARNING: Pattern generated {dates.Count} dates!");
                Console.WriteLine($"   Pattern: {rule} from {patternStartDate:yyyy-MM-dd} to {patternEndDate:yyyy-MM-dd}");
                Console.WriteLine($"   This might indicate a recurrence rule interpretation issue.");
            }

            foreach (var date in dates)
            {
                materializedList.Add(new ScheduleOccurrence
                {
                    ScheduleId = scheduleId,
                    ClientName = clientName,
                    ClientEmail = reader.IsDBNull(reader.GetOrdinal("client_email")) ? null : reader.GetString(reader.GetOrdinal("client_email")),
                    ClientCity = reader.IsDBNull(reader.GetOrdinal("client_city")) ? null : reader.GetString(reader.GetOrdinal("client_city")),
                    ClientState = reader.IsDBNull(reader.GetOrdinal("client_state")) ? null : reader.GetString(reader.GetOrdinal("client_state")),

                    CaregiverName = caregiverName,
                    CaregiverEmail = reader.IsDBNull(reader.GetOrdinal("caregiver_email")) ? null : reader.GetString(reader.GetOrdinal("caregiver_email")),
                    CaregiverCity = reader.IsDBNull(reader.GetOrdinal("caregiver_city")) ? null : reader.GetString(reader.GetOrdinal("caregiver_city")),
                    CaregiverState = reader.IsDBNull(reader.GetOrdinal("caregiver_state")) ? null : reader.GetString(reader.GetOrdinal("caregiver_state")),
                    SkillLevel = reader.IsDBNull(reader.GetOrdinal("skill_level")) ? null : reader.GetString(reader.GetOrdinal("skill_level")),
                    HourlyRate = reader.IsDBNull(reader.GetOrdinal("hourly_rate")) ? (decimal?)null : reader.GetDecimal(reader.GetOrdinal("hourly_rate")),

                    ServiceType = reader.IsDBNull(reader.GetOrdinal("service_type")) ? null : reader.GetString(reader.GetOrdinal("service_type")),
                    OccurrenceDate = date,
                    StartTime = startTime,
                    EndTime = endTime,
                    RecurrenceRule = rule,
                    IsAvailable = null, // Removed complex JOIN
                    ComplianceStatus = null // Removed complex JOIN
                });
            }
        }

        // Display materialized occurrences
        Console.WriteLine("\n=== Materialized Schedules ===");
        Console.WriteLine($"Total occurrences found: {materializedList.Count}");

        if (materializedList.Count > 50)
        {
            Console.WriteLine("⚠️  Large number of occurrences detected. Showing first 50 and last 10...");
            Console.WriteLine("\nFirst 50 occurrences:");
            for (int i = 0; i < 50; i++)
            {
                var occ = materializedList[i];
                Console.WriteLine($"{occ.OccurrenceDate:yyyy-MM-dd} | {occ.ClientName} | {occ.CaregiverName} | {occ.ServiceType}");
            }

            Console.WriteLine("\n... [occurrences omitted] ...");

            Console.WriteLine("\nLast 10 occurrences:");
            for (int i = Math.Max(0, materializedList.Count - 10); i < materializedList.Count; i++)
            {
                var occ = materializedList[i];
                Console.WriteLine($"{occ.OccurrenceDate:yyyy-MM-dd} | {occ.ClientName} | {occ.CaregiverName} | {occ.ServiceType}");
            }
        }
        else
        {
            foreach (var occ in materializedList)
            {
                Console.WriteLine($"{occ.OccurrenceDate:yyyy-MM-dd} | {occ.ClientName} | {occ.CaregiverName} | {occ.ServiceType}");
            }
        }

        Console.WriteLine($"\n✅ Total Occurrences: {materializedList.Count}");
    }


    // INSERT METHODS
    static int InsertSchedule(NpgsqlConnection conn, NpgsqlTransaction tran,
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


    static void InsertSchedulePatternWithDetails(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId,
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

    // Helper method to get client ID by name
    static int? GetClientIdByName(NpgsqlConnection conn, string clientName)
    {
        string sql = "SELECT client_id FROM client WHERE client_name = @client_name;";
        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@client_name", clientName);

        var result = cmd.ExecuteScalar();
        return result as int?;
    }

    // Helper method to get caregiver ID by name
    static int? GetCaregiverIdByName(NpgsqlConnection conn, string caregiverName)
    {
        string sql = "SELECT caregiver_id FROM caregiver WHERE caregiver_name = @caregiver_name;";
        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@caregiver_name", caregiverName);

        var result = cmd.ExecuteScalar();
        return result as int?;
    }



    // Test method for demo purposes - creates fake profile when no database connection
    static CaregiverConstraints GetCaregiverProfileForTesting(string caregiverName)
    {
        return caregiverName.ToLower() switch
        {
            "ravi" => new CaregiverConstraints
            {
                CaregiverName = "ravi",
                MaxDailyHours = 12,
                MaxWeeklyHours = 50,
                LicenseExpiry = new DateTime(2025, 12, 31),
                InsuranceExpiry = new DateTime(2026, 6, 30),
                UnavailablePeriods = new List<UnavailabilityPeriod>
                {
                    new() { StartDate = new DateTime(2025, 11, 15), EndDate = new DateTime(2025, 11, 17), Reason = "Personal leave" }
                },
                NotPreferredClients = new List<string> { "difficult_client" }
            },
            "alice" => new CaregiverConstraints
            {
                CaregiverName = "alice",
                MaxDailyHours = 10,
                MaxWeeklyHours = 40,
                LicenseExpiry = new DateTime(2025, 11, 5), // Expired!
                InsuranceExpiry = new DateTime(2026, 3, 15),
                UnavailablePeriods = new List<UnavailabilityPeriod>(),
                NotPreferredClients = new List<string>()
            },
            _ => new CaregiverConstraints
            {
                CaregiverName = caregiverName,
                MaxDailyHours = 8,
                MaxWeeklyHours = 40,
                LicenseExpiry = new DateTime(2026, 12, 31),
                InsuranceExpiry = new DateTime(2026, 12, 31),
                UnavailablePeriods = new List<UnavailabilityPeriod>(),
                NotPreferredClients = new List<string>()
            }
        };
    }

    // DEBUG AND TEST METHODS
    static void DebugTestMethod()
    {
        Console.WriteLine("\n=== Debug Test Method ===");
        Console.WriteLine("🔧 Testing conflict detection logic...");

        // Test sample data
        var testSchedule = new NewScheduleRequest
        {
            ClientName = "Test Client",
            CaregiverName = "alice", // This caregiver has expired license
            StartDate = new DateTime(2025, 11, 10),
            EndDate = new DateTime(2025, 11, 15),
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(20, 0, 0), // 12-hour shift
            RecurrenceRule = "2 1 0", // Daily
            ServiceType = "Physical Therapy"
        };

        Console.WriteLine($"Testing schedule for: {testSchedule.CaregiverName}");
        Console.WriteLine($"Client: {testSchedule.ClientName}");
        Console.WriteLine($"Period: {testSchedule.StartDate:yyyy-MM-dd} to {testSchedule.EndDate:yyyy-MM-dd}");
        Console.WriteLine($"Time: {testSchedule.StartTime:hh\\:mm} - {testSchedule.EndTime:hh\\:mm}");
        Console.WriteLine($"Rule: {testSchedule.RecurrenceRule}");

        // Test materialization
        var occurrences = RecurrenceMaterializer.Materialize(
            testSchedule.StartDate,
            testSchedule.EndDate,
            testSchedule.RecurrenceRule);

        Console.WriteLine($"📅 Materialized {occurrences.Count} occurrences:");
        foreach (var date in occurrences)
        {
            Console.WriteLine($"  - {date:yyyy-MM-dd} ({date.DayOfWeek})");
        }

        // Test conflict detection without database
        var conflicts = TestConflictDetection(testSchedule);

        if (conflicts.Any())
        {
            Console.WriteLine($"\n⚠️ Found {conflicts.Count} conflicts:");
            foreach (var conflict in conflicts.OrderBy(c => c.Date).ThenBy(c => c.Severity))
            {
                string severityIcon = conflict.Severity switch
                {
                    "Critical" => "🔴",
                    "High" => "🟠",
                    "Medium" => "🟡",
                    "Low" => "🟢",
                    _ => "⚪"
                };
                Console.WriteLine($"  {severityIcon} [{conflict.Type}] {conflict.Description} ({conflict.Date:MM-dd})");
            }
        }
        else
        {
            Console.WriteLine("\n✅ No conflicts detected.");
        }

        Console.WriteLine("\n🔧 Debug test completed.");
    }

    static void TestInsertScheduleFlow()
    {
        Console.WriteLine("\n=== Test Insert Schedule Flow (No Database) ===");
        Console.WriteLine("This is a demo mode for testing conflict detection logic.");

        // Simulate user input
        Console.Write("Enter client name: ");
        string clientName = Console.ReadLine() ?? "Test Client";

        Console.Write("Enter caregiver name (try 'alice' for expired license or 'ravi' for unavailability): ");
        string caregiverName = Console.ReadLine() ?? "alice";

        Console.Write("Enter start date (yyyy-MM-dd): ");
        DateTime startDate = DateTime.TryParse(Console.ReadLine(), out var sd) ? sd : new DateTime(2025, 11, 10);

        Console.Write("Enter end date (yyyy-MM-dd): ");
        DateTime endDate = DateTime.TryParse(Console.ReadLine(), out var ed) ? ed : new DateTime(2025, 11, 15);

        Console.Write("Enter start time (HH:mm): ");
        TimeSpan startTime = TimeSpan.TryParse(Console.ReadLine(), out var st) ? st : new TimeSpan(8, 0, 0);

        Console.Write("Enter end time (HH:mm): ");
        TimeSpan endTime = TimeSpan.TryParse(Console.ReadLine(), out var et) ? et : new TimeSpan(20, 0, 0);

        Console.Write("Enter recurrence rule (e.g., '2 1 0'): ");
        string recurrenceRule = Console.ReadLine() ?? "2 1 0";

        var testSchedule = new NewScheduleRequest
        {
            ClientName = clientName,
            CaregiverName = caregiverName,
            StartDate = startDate,
            EndDate = endDate,
            StartTime = startTime,
            EndTime = endTime,
            RecurrenceRule = recurrenceRule,
            ServiceType = "Test Service"
        };

        Console.WriteLine("\n🔍 Checking for conflicts...");
        var conflicts = TestConflictDetection(testSchedule);

        if (conflicts.Any())
        {
            Console.WriteLine($"\n⚠️ Found {conflicts.Count} potential conflicts:");
            Console.WriteLine(new string('=', 60));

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
                    Console.WriteLine($"  {severityIcon} [{conflict.Type}] {conflict.Description}");
                }
            }

            Console.WriteLine(new string('=', 60));
            Console.WriteLine("In a real scenario, you would choose to ignore or cancel here.");
        }
        else
        {
            Console.WriteLine("✅ No conflicts detected.");
        }

        Console.WriteLine("\n✅ Test completed successfully!");
    }

    static List<ScheduleConflict> TestConflictDetection(NewScheduleRequest newSchedule)
    {
        var conflicts = new List<ScheduleConflict>();

        // Materialize the schedule
        var occurrences = RecurrenceMaterializer.Materialize(
            newSchedule.StartDate,
            newSchedule.EndDate,
            newSchedule.RecurrenceRule);

        foreach (var occurrenceDate in occurrences)
        {
            // Test compliance conflicts
            var caregiverProfile = GetCaregiverProfileForTesting(newSchedule.CaregiverName);

            if (caregiverProfile.LicenseExpiry.HasValue && occurrenceDate > caregiverProfile.LicenseExpiry.Value)
            {
                conflicts.Add(new ScheduleConflict
                {
                    Type = "CaregiverComplianceExpired",
                    Description = $"License expired on {caregiverProfile.LicenseExpiry.Value:yyyy-MM-dd}",
                    Date = occurrenceDate,
                    CaregiverName = newSchedule.CaregiverName,
                    ClientName = newSchedule.ClientName,
                    Severity = "Critical"
                });
            }

            // Test hour limits
            var shiftHours = (newSchedule.EndTime - newSchedule.StartTime).TotalHours;
            if (shiftHours > caregiverProfile.MaxDailyHours)
            {
                conflicts.Add(new ScheduleConflict
                {
                    Type = "ExceedsDailyHourLimit",
                    Description = $"Shift duration ({shiftHours:F1}h) exceeds daily limit ({caregiverProfile.MaxDailyHours}h)",
                    Date = occurrenceDate,
                    CaregiverName = newSchedule.CaregiverName,
                    ClientName = newSchedule.ClientName,
                    Severity = "Medium"
                });
            }

            // Test unavailability
            foreach (var unavailable in caregiverProfile.UnavailablePeriods)
            {
                if (occurrenceDate.Date >= unavailable.StartDate.Date &&
                    occurrenceDate.Date <= unavailable.EndDate.Date)
                {
                    conflicts.Add(new ScheduleConflict
                    {
                        Type = "CaregiverNotAvailable",
                        Description = $"Caregiver unavailable ({unavailable.Reason})",
                        Date = occurrenceDate,
                        CaregiverName = newSchedule.CaregiverName,
                        ClientName = newSchedule.ClientName,
                        Severity = "Medium"
                    });
                }
            }
        }

        return conflicts;
    }

    // HELPER METHODS FOR UPDATE FUNCTIONALITY
    static void ShowAvailableSchedules(NpgsqlConnection conn)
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

    static void UpdateThisOnly(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId, DateTime occurrenceDate,
        TimeSpan? newStartTime, TimeSpan? newEndTime, string? newCaregiverName, string? newServiceType, string? newRecurrenceRule)
    {
        // Get current schedule pattern
        var currentPattern = GetSchedulePattern(conn, tran, scheduleId);
        if (currentPattern == null)
        {
            throw new Exception("Schedule pattern not found");
        }

        // Calculate dates for the three patterns
        DateTime dayBefore = occurrenceDate.AddDays(-1);
        DateTime dayAfter = occurrenceDate.AddDays(1);

        // Update the main schedule table to span the entire range
        DateTime newStartDate = currentPattern.StartDate;
        DateTime newEndDate = currentPattern.EndDate;

        string updateScheduleSql = @"
            UPDATE schedule SET start_date = @start_date, end_date = @end_date, modified_on = NOW() 
            WHERE schedule_id = @id;
        ";
        using var updateCmd = new NpgsqlCommand(updateScheduleSql, conn, tran);
        updateCmd.Parameters.AddWithValue("@id", scheduleId);
        updateCmd.Parameters.AddWithValue("@start_date", newStartDate);
        updateCmd.Parameters.AddWithValue("@end_date", newEndDate);
        updateCmd.ExecuteNonQuery();

        // Delete the original pattern first, then add the new patterns
        string deleteOriginalSql = @"DELETE FROM schedule_pattern WHERE schedule_id = @id;";
        using var deleteCmd = new NpgsqlCommand(deleteOriginalSql, conn, tran);
        deleteCmd.Parameters.AddWithValue("@id", scheduleId);
        deleteCmd.ExecuteNonQuery();

        // Now create the new patterns
        if (currentPattern.StartDate < occurrenceDate)
        {
            CreateSchedulePattern(conn, tran, scheduleId, currentPattern.StartDate, dayBefore,
                currentPattern.StartTime, currentPattern.EndTime, currentPattern.CaregiverName,
                currentPattern.ServiceType, currentPattern.RecurrenceRule);
        }

        // Single occurrence pattern - always use "1 1" for single occurrence
        // Note: Recurrence rule changes don't apply to single occurrence updates
        CreateSchedulePattern(conn, tran, scheduleId, occurrenceDate, occurrenceDate,
            newStartTime ?? currentPattern.StartTime,
            newEndTime ?? currentPattern.EndTime,
            newCaregiverName ?? currentPattern.CaregiverName,
            newServiceType ?? currentPattern.ServiceType,
            "1 1"); // Always single occurrence for "Update This Only"

        if (currentPattern.EndDate > occurrenceDate)
        {
            CreateSchedulePattern(conn, tran, scheduleId, dayAfter, currentPattern.EndDate,
                currentPattern.StartTime, currentPattern.EndTime, currentPattern.CaregiverName,
                currentPattern.ServiceType, currentPattern.RecurrenceRule);
        }
    }

    static void UpdateThisAndForward(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId, DateTime occurrenceDate,
        TimeSpan? newStartTime, TimeSpan? newEndTime, string? newCaregiverName, string? newServiceType, string? newRecurrenceRule)
    {
        // Get current schedule pattern
        var currentPattern = GetSchedulePattern(conn, tran, scheduleId);
        if (currentPattern == null)
        {
            throw new Exception("Schedule pattern not found");
        }

        // For "This and Forward", the selected date should be INCLUDED in the new pattern
        DateTime dayBefore = occurrenceDate.AddDays(-1);

        // Update the main schedule table to span the entire range
        DateTime newStartDate = currentPattern.StartDate;
        DateTime newEndDate = currentPattern.EndDate;

        string updateScheduleSql = @"
            UPDATE schedule SET start_date = @start_date, end_date = @end_date, modified_on = NOW() 
            WHERE schedule_id = @id;
        ";
        using var updateCmd = new NpgsqlCommand(updateScheduleSql, conn, tran);
        updateCmd.Parameters.AddWithValue("@id", scheduleId);
        updateCmd.Parameters.AddWithValue("@start_date", newStartDate);
        updateCmd.Parameters.AddWithValue("@end_date", newEndDate);
        updateCmd.ExecuteNonQuery();

        // Delete the original pattern first
        string deleteOriginalSql = @"DELETE FROM schedule_pattern WHERE schedule_id = @id;";
        using var deleteCmd = new NpgsqlCommand(deleteOriginalSql, conn, tran);
        deleteCmd.Parameters.AddWithValue("@id", scheduleId);
        deleteCmd.ExecuteNonQuery();

        // Create new patterns
        // Pattern 1: Original pattern until day BEFORE occurrence (if applicable)
        // This ensures the selected occurrence date is NOT in the old pattern
        if (currentPattern.StartDate < occurrenceDate)
        {
            CreateSchedulePattern(conn, tran, scheduleId, currentPattern.StartDate, dayBefore,
                currentPattern.StartTime, currentPattern.EndTime, currentPattern.CaregiverName,
                currentPattern.ServiceType, currentPattern.RecurrenceRule);
        }

        // Pattern 2: New pattern FROM the selected occurrence date forward (inclusive)
        // This ensures the selected occurrence date IS in the new pattern
        CreateSchedulePattern(conn, tran, scheduleId, occurrenceDate, currentPattern.EndDate,
            newStartTime ?? currentPattern.StartTime,
            newEndTime ?? currentPattern.EndTime,
            newCaregiverName ?? currentPattern.CaregiverName,
            newServiceType ?? currentPattern.ServiceType,
            newRecurrenceRule ?? currentPattern.RecurrenceRule);
    }

    static void UpdateAllOccurrences(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId,
        TimeSpan? newStartTime, TimeSpan? newEndTime, string? newCaregiverName, string? newServiceType, string? newRecurrenceRule)
    {
        // Get current schedule pattern to preserve unchanged values
        var currentPattern = GetSchedulePattern(conn, tran, scheduleId);
        if (currentPattern == null)
        {
            throw new Exception("Schedule not found");
        }

        Console.WriteLine("🔄 Updating all occurrences - replacing all patterns with single unified pattern...");

        // STEP 1: Delete ALL existing patterns for this schedule
        string deletePatternsSql = @"
            DELETE FROM schedule_pattern 
            WHERE schedule_id = @schedule_id;
        ";

        using (var deleteCmd = new NpgsqlCommand(deletePatternsSql, conn, tran))
        {
            deleteCmd.Parameters.AddWithValue("@schedule_id", scheduleId);
            int deletedCount = deleteCmd.ExecuteNonQuery();
            Console.WriteLine($"   ✅ Deleted {deletedCount} existing pattern(s)");
        }

        // STEP 2: Get caregiver ID for the new caregiver (or keep existing)
        string finalCaregiverName = newCaregiverName ?? currentPattern.CaregiverName;
        int? caregiverId = GetCaregiverIdByName(conn, finalCaregiverName);
        if (!caregiverId.HasValue)
        {
            throw new Exception($"Caregiver '{finalCaregiverName}' not found in database");
        }

        // STEP 3: Update schedule table dates if needed
        string updateScheduleSql = @"
            UPDATE schedule 
            SET modified_on = NOW()
            WHERE schedule_id = @schedule_id;
        ";

        using (var updateCmd = new NpgsqlCommand(updateScheduleSql, conn, tran))
        {
            updateCmd.Parameters.AddWithValue("@schedule_id", scheduleId);
            updateCmd.ExecuteNonQuery();
        }

        // STEP 4: Create ONE new pattern with all the updated settings
        string insertPatternSql = @"
            INSERT INTO schedule_pattern (
                schedule_id, caregiver_id, start_date, end_date, 
                start_time, end_time, service_type, recurrence_rule, 
                hourly_rate, is_active, created_on, modified_on
            ) VALUES (
                @schedule_id, @caregiver_id, @start_date, @end_date,
                @start_time, @end_time, @service_type, @recurrence_rule,
                @hourly_rate, @is_active, NOW(), NOW()
            );
        ";

        using (var insertCmd = new NpgsqlCommand(insertPatternSql, conn, tran))
        {
            insertCmd.Parameters.AddWithValue("@schedule_id", scheduleId);
            insertCmd.Parameters.AddWithValue("@caregiver_id", caregiverId.Value);
            insertCmd.Parameters.AddWithValue("@start_date", currentPattern.StartDate);
            insertCmd.Parameters.AddWithValue("@end_date", currentPattern.EndDate);
            insertCmd.Parameters.AddWithValue("@start_time", newStartTime ?? currentPattern.StartTime);
            insertCmd.Parameters.AddWithValue("@end_time", newEndTime ?? currentPattern.EndTime);
            insertCmd.Parameters.AddWithValue("@service_type", newServiceType ?? currentPattern.ServiceType ?? (object)DBNull.Value);
            insertCmd.Parameters.AddWithValue("@recurrence_rule", newRecurrenceRule ?? currentPattern.RecurrenceRule);
            insertCmd.Parameters.AddWithValue("@hourly_rate", (object)DBNull.Value); // Default or could be preserved from original
            insertCmd.Parameters.AddWithValue("@is_active", true);

            insertCmd.ExecuteNonQuery();
            Console.WriteLine("   ✅ Created new unified pattern for entire schedule");
        }

        Console.WriteLine("✅ Update All Occurrences completed - schedule now has single pattern");
    }

    // UTILITY CLASSES AND METHODS
    public class SchedulePatternInfo
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string CaregiverName { get; set; } = string.Empty;
        public string? ServiceType { get; set; }
        public string RecurrenceRule { get; set; } = string.Empty;
    }

    // Helper to get schedule info for conflict checking (without transaction)
    static ScheduleInfo? GetScheduleInfoForConflictCheck(NpgsqlConnection conn, int scheduleId)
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

    static SchedulePatternInfo? GetSchedulePattern(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId)
    {
        string sql = @"
            SELECT s.start_date, s.end_date, sp.start_time, sp.end_time, 
                   cg.caregiver_name, sp.service_type, sp.recurrence_rule
            FROM schedule s
            JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
            JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
            WHERE s.schedule_id = @id;
        ";

        using var cmd = new NpgsqlCommand(sql, conn, tran);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        using var reader = cmd.ExecuteReader();

        if (reader.Read())
        {
            return new SchedulePatternInfo
            {
                StartDate = reader.GetDateTime(reader.GetOrdinal("start_date")),
                EndDate = reader.GetDateTime(reader.GetOrdinal("end_date")),
                StartTime = reader.GetTimeSpan(reader.GetOrdinal("start_time")),
                EndTime = reader.GetTimeSpan(reader.GetOrdinal("end_time")),
                CaregiverName = reader.GetString(reader.GetOrdinal("caregiver_name")),
                ServiceType = reader.IsDBNull(reader.GetOrdinal("service_type")) ? null : reader.GetString(reader.GetOrdinal("service_type")),
                RecurrenceRule = reader.GetString(reader.GetOrdinal("recurrence_rule"))
            };
        }

        return null;
    }

    static void CreateSchedulePattern(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId,
        DateTime startDate, DateTime endDate, TimeSpan startTime, TimeSpan endTime,
        string caregiverName, string? serviceType, string recurrenceRule)
    {
        // Get caregiver ID from name
        int? caregiverId = GetCaregiverIdByName(conn, caregiverName);
        if (!caregiverId.HasValue)
        {
            throw new Exception($"Caregiver '{caregiverName}' not found in database");
        }

        string sql = @"
            INSERT INTO schedule_pattern (schedule_id, caregiver_id, start_date, end_date, start_time, end_time, 
                                        service_type, recurrence_rule)
            VALUES (@schedule_id, @caregiver_id, @start_date, @end_date, @start_time, @end_time, 
                    @service_type, @recurrence_rule);
        ";

        using var cmd = new NpgsqlCommand(sql, conn, tran);
        cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
        cmd.Parameters.AddWithValue("@caregiver_id", caregiverId.Value);
        cmd.Parameters.AddWithValue("@start_date", startDate);
        cmd.Parameters.AddWithValue("@end_date", endDate);
        cmd.Parameters.AddWithValue("@start_time", startTime);
        cmd.Parameters.AddWithValue("@end_time", endTime);
        cmd.Parameters.AddWithValue("@service_type", serviceType ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@recurrence_rule", recurrenceRule);

        cmd.ExecuteNonQuery();
    }

    // ========================================
    // SIMPLIFIED CONFLICT DETECTION ENGINE
    // ========================================
    public static class SimplifiedConflictDetector
    {
        // STEP 1: Fetch patterns from DB with extended date range (±7 days)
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

            Console.WriteLine($"📅 Fetching patterns from {extendedStartDate:yyyy-MM-dd} to {extendedEndDate:yyyy-MM-dd}{filterInfo}");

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

            Console.WriteLine($"   ✅ Fetched {patterns.Count} patterns");
            return patterns;
        }

        // STEP 2: Fetch all caregiver details (compliance, preferences, unavailability, limits)
        public static Dictionary<int, CaregiverData> FetchCaregiverData(
            NpgsqlConnection conn,
            List<int> caregiverIds)
        {
            var caregiverData = new Dictionary<int, CaregiverData>();

            if (!caregiverIds.Any()) return caregiverData;

            Console.WriteLine($"👥 Fetching data for {caregiverIds.Count} caregivers...");

            // Fetch basic caregiver info with constraints
            string caregiverSql = @"
                SELECT 
                    cg.caregiver_id,
                    cg.caregiver_name,
                    cc.max_daily_hours,
                    cc.max_weekly_hours,
                    cc.license_expiry,
                    cc.insurance_expiry,
                    cc.certification_expiry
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
                        CertificationExpiry = reader.IsDBNull(6) ? null : reader.GetDateTime(6)
                    };
                }
            }

            // Fetch unavailability periods from caregiver_unavailability table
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

            // Fetch client preferences (not preferred clients from caregiver_client_preferences table)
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

            Console.WriteLine($"   ✅ Loaded data for {caregiverData.Count} caregivers");
            return caregiverData;
        }

        // STEP 3: Materialize patterns into shifts, sorted by date/time with week start calculation
        // Helper: Load excluded dates from schedule_exceptions and shift_execution tables
        private static HashSet<(int scheduleId, DateTime date)> LoadExcludedDates(
            NpgsqlConnection conn,
            DateTime rangeStart,
            DateTime rangeEnd)
        {
            var excludedDates = new HashSet<(int scheduleId, DateTime date)>();

            // Load from schedule_exceptions (deleted occurrences) - if table exists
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
            catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P01") // Table doesn't exist
            {
                Console.WriteLine("   ℹ️  schedule_exceptions table not found - skipping exception check");
            }

            // Load from shift_execution (completed/approved shifts) - if table exists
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
            catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P01") // Table doesn't exist
            {
                Console.WriteLine("   ℹ️  shift_execution table not found - skipping execution check");
            }

            return excludedDates;
        }

        public static List<MaterializedShift> MaterializeAndSortShifts(
            NpgsqlConnection conn,
            List<PatternData> patterns,
            DateTime rangeStart,
            DateTime rangeEnd)
        {
            var shifts = new List<MaterializedShift>();

            // Extend range by WEEKLY_THRESHOLD_DAYS for accurate weekly hour calculations
            // This ensures we capture full week context even if week starts before task start date
            var extendedRangeStart = rangeStart.AddDays(-WEEKLY_THRESHOLD_DAYS);
            var extendedRangeEnd = rangeEnd.AddDays(WEEKLY_THRESHOLD_DAYS);

            Console.WriteLine($"🔄 Materializing patterns into shifts...");
            Console.WriteLine($"   📅 Task range: {rangeStart:yyyy-MM-dd} to {rangeEnd:yyyy-MM-dd}");
            Console.WriteLine($"   📅 Extended range (±{WEEKLY_THRESHOLD_DAYS} days): {extendedRangeStart:yyyy-MM-dd} to {extendedRangeEnd:yyyy-MM-dd}");

            // ⭐ Load excluded dates (exceptions + completed shifts)
            var excludedDates = LoadExcludedDates(conn, extendedRangeStart, extendedRangeEnd);
            if (excludedDates.Any())
            {
                Console.WriteLine($"   🚫 Loaded {excludedDates.Count} excluded dates (deleted occurrences + completed shifts)");
            }

            // Get client names for each schedule
            var scheduleClientMap = new Dictionary<int, string>();
            var scheduleIds = patterns.Select(p => p.ScheduleId).Distinct().ToList();

            if (scheduleIds.Any())
            {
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
                    scheduleClientMap[reader.GetInt32(0)] = reader.GetString(1);
                }
            }

            // Materialize each pattern according to its recurrence rule
            int patternCount = 0;
            foreach (var pattern in patterns)
            {
                patternCount++;

                // Each pattern has its own recurrence rule (important after pattern splits)
                var occurrences = RecurrenceMaterializer.Materialize(
                    pattern.StartDate,
                    pattern.EndDate,
                    pattern.RecurrenceRule  // ✅ Using pattern's own recurrence rule
                );

                // Filter to extended range (±7 days) for accurate weekly hour calculations
                // This includes shifts before/after task dates that may be in same week
                var relevantOccurrences = occurrences
                    .Where(d => d >= extendedRangeStart && d <= extendedRangeEnd)
                    .ToList();

                // ⭐ Exclude dates from schedule_exceptions and shift_execution
                var beforeExclusion = relevantOccurrences.Count;
                relevantOccurrences = relevantOccurrences
                    .Where(d => !excludedDates.Contains((pattern.ScheduleId, d)))
                    .ToList();
                var excludedCount = beforeExclusion - relevantOccurrences.Count;

                string clientName = scheduleClientMap.TryGetValue(pattern.ScheduleId, out var name)
                    ? name
                    : "Unknown";

                // Debug output for first few patterns
                if (patternCount <= 3)
                {
                    var exclusionNote = excludedCount > 0 ? $" ({excludedCount} excluded)" : "";
                    Console.WriteLine($"   📋 Pattern {pattern.PatternId} (Schedule {pattern.ScheduleId}): " +
                                    $"Rule '{pattern.RecurrenceRule}' → {relevantOccurrences.Count} occurrences{exclusionNote} " +
                                    $"from {pattern.StartDate:yyyy-MM-dd} to {pattern.EndDate:yyyy-MM-dd}");
                }

                foreach (var occurrence in relevantOccurrences)
                {
                    var weekStart = GetWeekStartDate(occurrence, WEEK_START_DAY);
                    var durationHours = (pattern.EndTime - pattern.StartTime).TotalHours;

                    shifts.Add(new MaterializedShift
                    {
                        ScheduleId = pattern.ScheduleId,
                        PatternId = pattern.PatternId,
                        Date = occurrence,
                        StartTime = pattern.StartTime,
                        EndTime = pattern.EndTime,
                        CaregiverId = pattern.CaregiverId,
                        CaregiverName = pattern.CaregiverName,
                        ClientName = clientName,
                        DurationHours = durationHours,
                        WeekStartDate = weekStart
                    });
                }
            }

            // Sort by caregiver, then date, then start time (for efficient conflict detection)
            shifts = shifts
                .OrderBy(s => s.CaregiverId)
                .ThenBy(s => s.Date)
                .ThenBy(s => s.StartTime)
                .ToList();

            // Count shifts within actual task range vs extended range
            var taskRangeShifts = shifts.Count(s => s.Date >= rangeStart && s.Date <= rangeEnd);
            var extendedRangeShifts = shifts.Count - taskRangeShifts;

            Console.WriteLine($"   ✅ Materialized {shifts.Count} total shifts from {patterns.Count} pattern(s)");
            Console.WriteLine($"      • {taskRangeShifts} shifts in task date range");
            Console.WriteLine($"      • {extendedRangeShifts} shifts in extended range (for weekly calculations)");
            Console.WriteLine($"   📊 Shifts span {shifts.GroupBy(s => s.Date).Count()} unique days");
            Console.WriteLine($"   👥 Involving {shifts.GroupBy(s => s.CaregiverId).Count()} caregiver(s)");

            return shifts;
        }

        // 🚀 OPTIMIZED: Single-pass calculation with conflict detection flags
        public static (List<MaterializedShift> shifts, List<ConflictResult> conflicts) MaterializeAndDetectConflicts(NpgsqlConnection conn, List<PatternData> patterns, DateTime rangeStart, DateTime rangeEnd, Dictionary<int, CaregiverData> caregiverData)
        {
            var shifts = new List<MaterializedShift>();
            var conflicts = new List<ConflictResult>();

            // Extend range by WEEKLY_THRESHOLD_DAYS
            var extendedRangeStart = rangeStart.AddDays(-WEEKLY_THRESHOLD_DAYS);
            var extendedRangeEnd = rangeEnd.AddDays(WEEKLY_THRESHOLD_DAYS);

            Console.WriteLine($"🔄 Materializing patterns and detecting conflicts (single-pass optimization)...");
            Console.WriteLine($"   📅 Task range: {rangeStart:yyyy-MM-dd} to {rangeEnd:yyyy-MM-dd}");

            // Load excluded dates
            var excludedDates = LoadExcludedDates(conn, extendedRangeStart, extendedRangeEnd);

            // Get client names for schedules
            var scheduleClientMap = new Dictionary<int, string>();
            var scheduleIds = patterns.Select(p => p.ScheduleId).Distinct().ToList();

            if (scheduleIds.Any())
            {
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
                    scheduleClientMap[reader.GetInt32(0)] = reader.GetString(1);
                }
            }

            // Materialize patterns
            foreach (var pattern in patterns)
            {
                var occurrences = RecurrenceMaterializer.Materialize(
                    pattern.StartDate,
                    pattern.EndDate,
                    pattern.RecurrenceRule
                );

                var relevantOccurrences = occurrences
                    .Where(d => d >= extendedRangeStart && d <= extendedRangeEnd)
                    .Where(d => !excludedDates.Contains((pattern.ScheduleId, d)))
                    .ToList();

                string clientName = scheduleClientMap.TryGetValue(pattern.ScheduleId, out var name)
                    ? name
                    : "Unknown";

                foreach (var occurrence in relevantOccurrences)
                {
                    var weekStart = GetWeekStartDate(occurrence, WEEK_START_DAY);
                    var durationHours = (pattern.EndTime - pattern.StartTime).TotalHours;

                    shifts.Add(new MaterializedShift
                    {
                        ScheduleId = pattern.ScheduleId,
                        PatternId = pattern.PatternId,
                        Date = occurrence,
                        StartTime = pattern.StartTime,
                        EndTime = pattern.EndTime,
                        CaregiverId = pattern.CaregiverId,
                        CaregiverName = pattern.CaregiverName,
                        ClientName = clientName,
                        DurationHours = durationHours,
                        WeekStartDate = weekStart
                    });
                }
            }

            // Sort for efficient processing
            shifts = shifts
                .OrderBy(s => s.CaregiverId)
                .ThenBy(s => s.Date)
                .ThenBy(s => s.StartTime)
                .ToList();

            Console.WriteLine($"   ✅ Materialized {shifts.Count} shifts");
            Console.WriteLine($"   🔍 Running single-pass conflict detection...");

            // 🚀 SINGLE-PASS: Calculate hours + detect all conflicts in ONE loop
            var dailyHoursTracker = new Dictionary<(int caregiverId, DateTime date), double>();
            var weeklyHoursTracker = new Dictionary<(int caregiverId, DateTime weekStart), double>();
            var previousShift = (MaterializedShift?)null;

            int complianceIssues = 0;
            int preferenceIssues = 0;
            int unavailabilityIssues = 0;
            int overlapIssues = 0;
            int dailyLimitIssues = 0;
            int weeklyLimitIssues = 0;

            for (int i = 0; i < shifts.Count; i++)
            {
                var shift = shifts[i];
                var caregiver = caregiverData.GetValueOrDefault(shift.CaregiverId);

                // ============================================================
                // 1. CUMULATIVE HOURS CALCULATION
                // ============================================================
                var dailyKey = (shift.CaregiverId, shift.Date);
                if (!dailyHoursTracker.ContainsKey(dailyKey))
                    dailyHoursTracker[dailyKey] = 0;
                dailyHoursTracker[dailyKey] += shift.DurationHours;
                shift.CumulativeDailyHours = dailyHoursTracker[dailyKey];

                var weeklyKey = (shift.CaregiverId, shift.WeekStartDate);
                if (!weeklyHoursTracker.ContainsKey(weeklyKey))
                    weeklyHoursTracker[weeklyKey] = 0;
                weeklyHoursTracker[weeklyKey] += shift.DurationHours;
                shift.CumulativeWeeklyHours = weeklyHoursTracker[weeklyKey];

                // ============================================================
                // 2. COMPLIANCE CHECK (License, Insurance, Certification)
                // ============================================================
                if (caregiver != null && shift.Date >= rangeStart && shift.Date <= rangeEnd)
                {
                    DateTime? earliestExpiry = null;
                    string? expiryType = null;

                    if (caregiver.LicenseExpiry.HasValue && shift.Date >= caregiver.LicenseExpiry.Value)
                    {
                        earliestExpiry = caregiver.LicenseExpiry.Value;
                        expiryType = "License";
                    }
                    if (caregiver.InsuranceExpiry.HasValue && shift.Date >= caregiver.InsuranceExpiry.Value)
                    {
                        if (!earliestExpiry.HasValue || caregiver.InsuranceExpiry.Value < earliestExpiry.Value)
                        {
                            earliestExpiry = caregiver.InsuranceExpiry.Value;
                            expiryType = "Insurance";
                        }
                    }
                    if (caregiver.CertificationExpiry.HasValue && shift.Date >= caregiver.CertificationExpiry.Value)
                    {
                        if (!earliestExpiry.HasValue || caregiver.CertificationExpiry.Value < earliestExpiry.Value)
                        {
                            earliestExpiry = caregiver.CertificationExpiry.Value;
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
                        complianceIssues++;
                    }

                    // ============================================================
                    // 3. CLIENT PREFERENCE CHECK
                    // ============================================================
                    if (caregiver.NotPreferredClients.Contains(shift.ClientName))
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
                        preferenceIssues++;
                    }

                    // ============================================================
                    // 4. UNAVAILABILITY CHECK
                    // ============================================================
                    foreach (var unavailability in caregiver.UnavailablePeriods)
                    {
                        if (shift.Date >= unavailability.StartDate && shift.Date <= unavailability.EndDate)
                        {
                            bool hasTimeConflict = false;

                            if (unavailability.StartTime.HasValue && unavailability.EndTime.HasValue)
                            {
                                // Check time overlap
                                if (shift.StartTime < unavailability.EndTime.Value &&
                                    shift.EndTime > unavailability.StartTime.Value)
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

                                conflicts.Add(new ConflictResult
                                {
                                    Type = ConflictType.CaregiverNotAvailable,
                                    Description = $"Caregiver unavailable{timeDetail}: {unavailability.Reason}",
                                    AffectedDate = shift.Date,
                                    CaregiverName = shift.CaregiverName,
                                    ClientName = shift.ClientName,
                                    Severity = "High"
                                });
                                unavailabilityIssues++;
                            }
                        }
                    }
                }

                // ============================================================
                // 5. TIME OVERLAP CHECK (with previous shift of same caregiver)
                // ============================================================
                if (previousShift != null &&
                    previousShift.CaregiverId == shift.CaregiverId &&
                    previousShift.Date == shift.Date)
                {
                    // Check time overlap
                    if (shift.StartTime < previousShift.EndTime && shift.EndTime > previousShift.StartTime)
                    {
                        conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.ScheduleOverlap,
                            Description = $"Time overlap: {shift.StartTime:hh\\:mm}-{shift.EndTime:hh\\:mm} conflicts with {previousShift.StartTime:hh\\:mm}-{previousShift.EndTime:hh\\:mm} (Schedule {previousShift.ScheduleId})",
                            AffectedDate = shift.Date,
                            CaregiverName = shift.CaregiverName,
                            ClientName = shift.ClientName,
                            Severity = "High"
                        });
                        overlapIssues++;
                    }
                }

                // ============================================================
                // 6. DAILY HOUR LIMIT CHECK
                // ============================================================
                if (caregiver != null && shift.Date >= rangeStart && shift.Date <= rangeEnd)
                {
                    if (shift.CumulativeDailyHours > caregiver.MaxDailyHours)
                    {
                        // Only report once per day when limit is first exceeded
                        var prevDailyHours = shift.CumulativeDailyHours - shift.DurationHours;
                        if (prevDailyHours <= caregiver.MaxDailyHours)
                        {
                            conflicts.Add(new ConflictResult
                            {
                                Type = ConflictType.ExceedsDailyHourLimit,
                                Description = $"Daily hours {shift.CumulativeDailyHours:F1}h exceed limit {caregiver.MaxDailyHours}h",
                                AffectedDate = shift.Date,
                                CaregiverName = shift.CaregiverName,
                                Severity = "High"
                            });
                            dailyLimitIssues++;
                        }
                    }

                    // ============================================================
                    // 7. WEEKLY HOUR LIMIT CHECK
                    // ============================================================
                    if (shift.CumulativeWeeklyHours > caregiver.MaxWeeklyHours)
                    {
                        // Only report once per week when limit is first exceeded
                        var prevWeeklyHours = shift.CumulativeWeeklyHours - shift.DurationHours;
                        if (prevWeeklyHours <= caregiver.MaxWeeklyHours)
                        {
                            conflicts.Add(new ConflictResult
                            {
                                Type = ConflictType.ExceedsWeeklyHourLimit,
                                Description = $"Weekly hours {shift.CumulativeWeeklyHours:F1}h exceed limit {caregiver.MaxWeeklyHours}h (week starting {shift.WeekStartDate:yyyy-MM-dd})",
                                AffectedDate = shift.Date,
                                CaregiverName = shift.CaregiverName,
                                Severity = "High"
                            });
                            weeklyLimitIssues++;
                        }
                    }
                }

                previousShift = shift;
            }

            Console.WriteLine($"   ⚡ Single-pass complete:");
            Console.WriteLine($"      • Compliance issues: {complianceIssues}");
            Console.WriteLine($"      • Preference issues: {preferenceIssues}");
            Console.WriteLine($"      • Unavailability issues: {unavailabilityIssues}");
            Console.WriteLine($"      • Time overlaps: {overlapIssues}");
            Console.WriteLine($"      • Daily limit violations: {dailyLimitIssues}");
            Console.WriteLine($"      • Weekly limit violations: {weeklyLimitIssues}");
            Console.WriteLine($"   📊 Total conflicts detected: {conflicts.Count}");

            return (shifts, conflicts);
        }

        // Helper: Calculate week start date based on configured week start day
        public static DateTime GetWeekStartDate(DateTime date, DayOfWeek weekStartDay)
        {
            int daysFromWeekStart = ((int)date.DayOfWeek - (int)weekStartDay + 7) % 7;
            return date.AddDays(-daysFromWeekStart).Date;
        }

        // Main entry point: Simplified conflict detection
        public static List<ConflictResult> DetectConflictsSimplified(
            NpgsqlConnection conn,
            DateTime taskStartDate,
            DateTime taskEndDate,
            int? newCaregiverId = null,
            int? excludeScheduleId = null,
            TimeSpan? newStartTime = null,
            TimeSpan? newEndTime = null,
            string? newRecurrenceRule = null,
            int? filterCaregiverId = null,
            string? filterCaregiverName = null)
        {
            var conflicts = new List<ConflictResult>();
            var stopwatch = Stopwatch.StartNew();
            var initialMemory = GC.GetTotalMemory(false);

            Console.WriteLine("\n" + new string('=', 70));
            Console.WriteLine("🔍 SIMPLIFIED CONFLICT DETECTION (OPTIMIZED SINGLE-PASS)");
            Console.WriteLine(new string('=', 70));

            // STEP 1: Fetch patterns with threshold (with optional caregiver filter)
            var patterns = FetchPatternsWithThreshold(conn, taskStartDate, taskEndDate, excludeScheduleId, filterCaregiverId, filterCaregiverName);

            // STEP 2: Fetch caregiver data
            var caregiverIds = patterns.Select(p => p.CaregiverId).Distinct().ToList();
            if (newCaregiverId.HasValue && !caregiverIds.Contains(newCaregiverId.Value))
            {
                caregiverIds.Add(newCaregiverId.Value);
            }

            var caregiverData = FetchCaregiverData(conn, caregiverIds);

            // STEP 3: 🚀 OPTIMIZED SINGLE-PASS - Materialize + detect all conflicts in one go
            var (shifts, conflictsDetected) = MaterializeAndDetectConflicts(
                conn,
                patterns,
                taskStartDate,
                taskEndDate,
                caregiverData
            );

            conflicts.AddRange(conflictsDetected);

            // STEP 4: If we have new task details, check for overlaps with existing shifts
            if (newCaregiverId.HasValue && newStartTime.HasValue && newEndTime.HasValue)
            {
                List<DateTime>? newTaskOccurrenceDates = null;
                conflicts.AddRange(CheckNewTaskOverlaps(
                    shifts,
                    taskStartDate,
                    taskEndDate,
                    newCaregiverId.Value,
                    newStartTime.Value,
                    newEndTime.Value,
                    newRecurrenceRule ?? "2 1 0",  // Default to daily if not specified
                    out newTaskOccurrenceDates
                ));

                // Additional checks for new task on specific dates
                if (newTaskOccurrenceDates != null && newTaskOccurrenceDates.Any())
                {
                    Console.WriteLine($"   📅 Checking new task compliance on {newTaskOccurrenceDates.Count} occurrence dates");

                    // Get caregiver data for new task
                    if (caregiverData.TryGetValue(newCaregiverId.Value, out var newTaskCaregiver))
                    {
                        var newTaskDurationHours = (newEndTime.Value - newStartTime.Value).TotalHours;

                        // Check compliance/availability/limits for new task dates
                        foreach (var date in newTaskOccurrenceDates)
                        {
                            // Compliance check
                            DateTime? earliestExpiry = null;
                            string? expiryType = null;

                            if (newTaskCaregiver.LicenseExpiry.HasValue && date >= newTaskCaregiver.LicenseExpiry.Value)
                            {
                                earliestExpiry = newTaskCaregiver.LicenseExpiry.Value;
                                expiryType = "License";
                            }
                            if (newTaskCaregiver.InsuranceExpiry.HasValue && date >= newTaskCaregiver.InsuranceExpiry.Value)
                            {
                                if (!earliestExpiry.HasValue || newTaskCaregiver.InsuranceExpiry.Value < earliestExpiry.Value)
                                {
                                    earliestExpiry = newTaskCaregiver.InsuranceExpiry.Value;
                                    expiryType = "Insurance";
                                }
                            }
                            if (newTaskCaregiver.CertificationExpiry.HasValue && date >= newTaskCaregiver.CertificationExpiry.Value)
                            {
                                if (!earliestExpiry.HasValue || newTaskCaregiver.CertificationExpiry.Value < earliestExpiry.Value)
                                {
                                    earliestExpiry = newTaskCaregiver.CertificationExpiry.Value;
                                    expiryType = "Certification";
                                }
                            }

                            if (earliestExpiry.HasValue && expiryType != null)
                            {
                                conflicts.Add(new ConflictResult
                                {
                                    Type = ConflictType.CaregiverComplianceExpired,
                                    Description = $"New task: {expiryType} expired on {earliestExpiry.Value:yyyy-MM-dd}",
                                    AffectedDate = date,
                                    CaregiverName = newTaskCaregiver.CaregiverName,
                                    Severity = "High"
                                });
                            }

                            // Unavailability check
                            foreach (var unavailability in newTaskCaregiver.UnavailablePeriods)
                            {
                                if (date >= unavailability.StartDate && date <= unavailability.EndDate)
                                {
                                    bool hasTimeConflict = false;

                                    if (unavailability.StartTime.HasValue && unavailability.EndTime.HasValue)
                                    {
                                        if (newStartTime < unavailability.EndTime.Value && newEndTime > unavailability.StartTime.Value)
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
                                            Description = $"New task: Caregiver unavailable{timeDetail}: {unavailability.Reason}",
                                            AffectedDate = date,
                                            CaregiverName = newTaskCaregiver.CaregiverName,
                                            Severity = "High"
                                        });
                                    }
                                }
                            }

                            // Daily hour limit check
                            var existingDailyHours = shifts
                                .Where(s => s.CaregiverId == newCaregiverId.Value && s.Date == date)
                                .Sum(s => s.DurationHours);

                            var totalDailyHours = existingDailyHours + newTaskDurationHours;

                            if (totalDailyHours > newTaskCaregiver.MaxDailyHours)
                            {
                                conflicts.Add(new ConflictResult
                                {
                                    Type = ConflictType.ExceedsDailyHourLimit,
                                    Description = $"New task would cause daily hours ({totalDailyHours:F1}h) to exceed limit {newTaskCaregiver.MaxDailyHours}h",
                                    AffectedDate = date,
                                    CaregiverName = newTaskCaregiver.CaregiverName,
                                    Severity = "High"
                                });
                            }

                            // Weekly hour limit check
                            var weekStart = GetWeekStartDate(date, WEEK_START_DAY);
                            var weekEnd = weekStart.AddDays(7);

                            var existingWeeklyHours = shifts
                                .Where(s => s.CaregiverId == newCaregiverId.Value && s.Date >= weekStart && s.Date < weekEnd)
                                .Sum(s => s.DurationHours);

                            // Count new task occurrences in this week
                            var newTaskHoursThisWeek = newTaskOccurrenceDates
                                .Where(d => d >= weekStart && d < weekEnd)
                                .Count() * newTaskDurationHours;

                            var totalWeeklyHours = existingWeeklyHours + newTaskHoursThisWeek;

                            if (totalWeeklyHours > newTaskCaregiver.MaxWeeklyHours)
                            {
                                // Only report once per week
                                if (date == newTaskOccurrenceDates.Where(d => d >= weekStart && d < weekEnd).Min())
                                {
                                    conflicts.Add(new ConflictResult
                                    {
                                        Type = ConflictType.ExceedsWeeklyHourLimit,
                                        Description = $"New task would cause weekly hours ({totalWeeklyHours:F1}h) to exceed limit {newTaskCaregiver.MaxWeeklyHours}h (week starting {weekStart:yyyy-MM-dd})",
                                        AffectedDate = date,
                                        CaregiverName = newTaskCaregiver.CaregiverName,
                                        Severity = "High"
                                    });
                                }
                            }
                        }
                    }
                }
            }

            // Performance metrics
            stopwatch.Stop();
            var finalMemory = GC.GetTotalMemory(false);
            var metrics = new PerformanceMetrics
            {
                ExecutionTimeMs = stopwatch.ElapsedMilliseconds,
                MemoryUsedBytes = Math.Max(0, finalMemory - initialMemory),
                TotalOccurrencesChecked = shifts.Count,
                ConflictsFound = conflicts.Count,
                PhaseDescription = "Simplified Conflict Detection"
            };

            metrics.PrintMetrics();

            return conflicts;
        }

        // Conflict check methods (simplified versions)

        // Check if NEW task overlaps with existing shifts
        public static List<ConflictResult> CheckNewTaskOverlaps(
            List<MaterializedShift> existingShifts,
            DateTime newTaskStartDate,
            DateTime newTaskEndDate,
            int newCaregiverId,
            TimeSpan newStartTime,
            TimeSpan newEndTime,
            string newRecurrenceRule,
            out List<DateTime>? newTaskOccurrenceDates)
        {
            var conflicts = new List<ConflictResult>();

            // Materialize the new task to get all its occurrence dates
            var newTaskOccurrences = RecurrenceMaterializer.Materialize(
                newTaskStartDate,
                newTaskEndDate,
                newRecurrenceRule
            );

            // Return the occurrence dates via out parameter so caller can filter other checks
            newTaskOccurrenceDates = newTaskOccurrences;

            Console.WriteLine($"   🔍 Checking {newTaskOccurrences.Count} new task occurrences against existing shifts...");

            // For each occurrence of the new task
            foreach (var newTaskDate in newTaskOccurrences)
            {
                // Find all existing shifts for this caregiver on this date
                var existingShiftsOnDate = existingShifts
                    .Where(s => s.CaregiverId == newCaregiverId && s.Date == newTaskDate)
                    .ToList();

                // Check each existing shift for time overlap
                foreach (var existingShift in existingShiftsOnDate)
                {
                    // Check if times overlap or are adjacent
                    // Overlap occurs if: new task starts before existing ends AND new task ends after existing starts
                    bool timesOverlap = newStartTime < existingShift.EndTime && newEndTime > existingShift.StartTime;
                    bool timesAdjacent = newEndTime == existingShift.StartTime || newStartTime == existingShift.EndTime;

                    if (timesOverlap || timesAdjacent)
                    {
                        string conflictType = timesAdjacent ? "adjacent (no break)" : "overlapping";

                        conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.ScheduleOverlap,
                            Description = $"New task has {conflictType} time with existing shift on {newTaskDate:yyyy-MM-dd}: " +
                                        $"New task: {newStartTime:hh\\:mm}-{newEndTime:hh\\:mm}, " +
                                        $"Existing shift: {existingShift.StartTime:hh\\:mm}-{existingShift.EndTime:hh\\:mm} " +
                                        $"(Schedule {existingShift.ScheduleId}, Client: {existingShift.ClientName})",
                            AffectedDate = newTaskDate,
                            CaregiverName = existingShift.CaregiverName,
                            ClientName = existingShift.ClientName,
                            Severity = "High"
                        });
                    }
                }
            }

            if (conflicts.Any())
            {
                Console.WriteLine($"   ⚠️  Found {conflicts.Count} time overlap conflicts with existing shifts");
            }
            else
            {
                Console.WriteLine($"   ✅ No time overlaps with existing shifts");
            }

            return conflicts;
        }

        private static List<ConflictResult> CheckCaregiverCompliance(
            List<MaterializedShift> shifts,
            Dictionary<int, CaregiverData> caregiverData)
        {
            var conflicts = new List<ConflictResult>();

            foreach (var shift in shifts)
            {
                if (!caregiverData.TryGetValue(shift.CaregiverId, out var data))
                    continue;

                // Check license expiry
                if (data.LicenseExpiry.HasValue && shift.Date >= data.LicenseExpiry.Value)
                {
                    conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.CaregiverComplianceExpired,
                        Description = $"Caregiver {shift.CaregiverName}'s license expired on {data.LicenseExpiry:yyyy-MM-dd}",
                        AffectedDate = shift.Date,
                        CaregiverName = shift.CaregiverName,
                        Severity = "High"
                    });
                }

                // Check insurance expiry
                if (data.InsuranceExpiry.HasValue && shift.Date >= data.InsuranceExpiry.Value)
                {
                    conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.CaregiverComplianceExpired,
                        Description = $"Caregiver {shift.CaregiverName}'s insurance expired on {data.InsuranceExpiry:yyyy-MM-dd}",
                        AffectedDate = shift.Date,
                        CaregiverName = shift.CaregiverName,
                        Severity = "High"
                    });
                }

                // Check certification expiry
                if (data.CertificationExpiry.HasValue && shift.Date >= data.CertificationExpiry.Value)
                {
                    conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.CaregiverComplianceExpired,
                        Description = $"Caregiver {shift.CaregiverName}'s certification expired on {data.CertificationExpiry:yyyy-MM-dd}",
                        AffectedDate = shift.Date,
                        CaregiverName = shift.CaregiverName,
                        Severity = "High"
                    });
                }
            }

            return conflicts;
        }

        private static List<ConflictResult> CheckCaregiverAvailability(
            List<MaterializedShift> shifts,
            Dictionary<int, CaregiverData> caregiverData)
        {
            var conflicts = new List<ConflictResult>();

            foreach (var shift in shifts)
            {
                if (!caregiverData.TryGetValue(shift.CaregiverId, out var data))
                    continue;

                foreach (var unavailable in data.UnavailablePeriods)
                {
                    // Check if shift falls within unavailable period
                    if (shift.Date >= unavailable.StartDate && shift.Date <= unavailable.EndDate)
                    {
                        // If time-specific unavailability, check times too
                        bool timeConflict = true;
                        if (unavailable.StartTime.HasValue && unavailable.EndTime.HasValue)
                        {
                            timeConflict = shift.StartTime < unavailable.EndTime &&
                                         shift.EndTime > unavailable.StartTime;
                        }

                        if (timeConflict)
                        {
                            conflicts.Add(new ConflictResult
                            {
                                Type = ConflictType.CaregiverNotAvailable,
                                Description = $"Caregiver {shift.CaregiverName} is unavailable: {unavailable.Reason}",
                                AffectedDate = shift.Date,
                                CaregiverName = shift.CaregiverName,
                                Severity = "High"
                            });
                        }
                    }
                }

                // Check client preferences
                if (data.NotPreferredClients.Contains(shift.ClientName))
                {
                    conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.CaregiverNotPreferred,
                        Description = $"Caregiver {shift.CaregiverName} is not preferred for client {shift.ClientName}",
                        AffectedDate = shift.Date,
                        CaregiverName = shift.CaregiverName,
                        ClientName = shift.ClientName,
                        Severity = "Medium"
                    });
                }
            }

            return conflicts;
        }

        // ✨ OPTIMIZED: Use pre-calculated cumulative hours from materialization
        private static List<ConflictResult> CheckDailyHourLimitsSimplified(
            List<MaterializedShift> shifts,
            Dictionary<int, CaregiverData> caregiverData,
            List<DateTime>? newTaskDates = null,
            int? newTaskCaregiverId = null,
            double? newTaskDurationHours = null)
        {
            var conflicts = new List<ConflictResult>();

            // If we have a new task, add its hours to the cumulative hours
            if (newTaskDates != null && newTaskCaregiverId.HasValue && newTaskDurationHours.HasValue)
            {
                foreach (var date in newTaskDates)
                {
                    // Find the last shift for this caregiver on this date (has cumulative hours)
                    var lastShiftOnDate = shifts
                        .Where(s => s.CaregiverId == newTaskCaregiverId.Value && s.Date == date)
                        .OrderByDescending(s => s.StartTime)
                        .FirstOrDefault();

                    // Calculate total hours including new task
                    var totalHours = (lastShiftOnDate?.CumulativeDailyHours ?? 0) + newTaskDurationHours.Value;

                    if (!caregiverData.TryGetValue(newTaskCaregiverId.Value, out var data))
                        continue;

                    if (totalHours > data.MaxDailyHours)
                    {
                        conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.ExceedsDailyHourLimit,
                            Description = $"Caregiver {data.CaregiverName} exceeds daily limit on {date:yyyy-MM-dd}: " +
                                        $"{totalHours:F1} hours scheduled (max: {data.MaxDailyHours})",
                            AffectedDate = date,
                            CaregiverName = data.CaregiverName,
                            Severity = "High"
                        });
                    }
                }
            }
            else
            {
                // No new task - check cumulative hours in existing shifts
                // Group by caregiver and date, get the last shift (has cumulative total)
                var dailyTotals = shifts
                    .GroupBy(s => new { s.CaregiverId, s.Date })
                    .Select(g => new
                    {
                        g.Key.CaregiverId,
                        g.Key.Date,
                        TotalHours = g.OrderByDescending(s => s.StartTime).First().CumulativeDailyHours
                    });

                foreach (var daily in dailyTotals)
                {
                    if (!caregiverData.TryGetValue(daily.CaregiverId, out var data))
                        continue;

                    if (daily.TotalHours > data.MaxDailyHours)
                    {
                        conflicts.Add(new ConflictResult
                        {
                            Type = ConflictType.ExceedsDailyHourLimit,
                            Description = $"Caregiver {data.CaregiverName} exceeds daily limit on {daily.Date:yyyy-MM-dd}: " +
                                        $"{daily.TotalHours:F1} hours scheduled (max: {data.MaxDailyHours})",
                            AffectedDate = daily.Date,
                            CaregiverName = data.CaregiverName,
                            Severity = "High"
                        });
                    }
                }
            }

            return conflicts;
        }

        // ✨ OPTIMIZED: Use pre-calculated cumulative hours from materialization
        private static List<ConflictResult> CheckWeeklyHourLimitsSimplified(
            List<MaterializedShift> shifts,
            Dictionary<int, CaregiverData> caregiverData,
            List<DateTime>? newTaskDates = null,
            int? newTaskCaregiverId = null,
            double? newTaskDurationHours = null)
        {
            var conflicts = new List<ConflictResult>();

            // If we have a new task, add its hours to the cumulative hours
            if (newTaskDates != null && newTaskCaregiverId.HasValue && newTaskDurationHours.HasValue)
            {
                // Get relevant weeks from new task dates
                var relevantWeeks = newTaskDates
                    .Select(d =>
                    {
                        int daysSinceWeekStart = ((int)d.DayOfWeek - (int)WEEK_START_DAY + 7) % 7;
                        return d.AddDays(-daysSinceWeekStart).Date;
                    })
                    .Distinct();

                foreach (var weekStart in relevantWeeks)
                {
                    // Find the last shift for this caregiver in this week (has cumulative hours)
                    var lastShiftInWeek = shifts
                        .Where(s => s.CaregiverId == newTaskCaregiverId.Value && s.WeekStartDate == weekStart)
                        .OrderByDescending(s => s.Date)
                        .ThenByDescending(s => s.StartTime)
                        .FirstOrDefault();

                    // Calculate total hours including new task
                    var totalHours = (lastShiftInWeek?.CumulativeWeeklyHours ?? 0) + newTaskDurationHours.Value;

                    if (!caregiverData.TryGetValue(newTaskCaregiverId.Value, out var data))
                        continue;

                    if (totalHours > data.MaxWeeklyHours)
                    {
                        var weekEnd = weekStart.AddDays(6);

                        // Get all dates in this week that are relevant (either from shifts or new task)
                        var datesInWeek = new HashSet<DateTime>();

                        // Add dates from existing shifts in this week
                        datesInWeek.UnionWith(shifts
                            .Where(s => s.CaregiverId == newTaskCaregiverId.Value && s.WeekStartDate == weekStart)
                            .Select(s => s.Date));

                        // Add dates from new task in this week
                        datesInWeek.UnionWith(newTaskDates.Where(d =>
                        {
                            int daysSinceWeekStart = ((int)d.DayOfWeek - (int)WEEK_START_DAY + 7) % 7;
                            return d.AddDays(-daysSinceWeekStart).Date == weekStart;
                        }));

                        // Create a conflict for each day in the week
                        foreach (var date in datesInWeek.OrderBy(d => d))
                        {
                            conflicts.Add(new ConflictResult
                            {
                                Type = ConflictType.ExceedsWeeklyHourLimit,
                                Description = $"Caregiver {data.CaregiverName} exceeds weekly limit for week {weekStart:yyyy-MM-dd} to {weekEnd:yyyy-MM-dd}: " +
                                            $"{totalHours:F1} hours scheduled (max: {data.MaxWeeklyHours})",
                                AffectedDate = date,
                                CaregiverName = data.CaregiverName,
                                Severity = "High"
                            });
                        }
                    }
                }
            }
            else
            {
                // No new task - check cumulative hours in existing shifts
                // Group by caregiver and week, get the last shift (has cumulative total)
                var weeklyTotals = shifts
                    .GroupBy(s => new { s.CaregiverId, s.WeekStartDate })
                    .Select(g => new
                    {
                        g.Key.CaregiverId,
                        g.Key.WeekStartDate,
                        TotalHours = g.OrderByDescending(s => s.Date).ThenByDescending(s => s.StartTime).First().CumulativeWeeklyHours
                    });

                foreach (var weekly in weeklyTotals)
                {
                    if (!caregiverData.TryGetValue(weekly.CaregiverId, out var data))
                        continue;

                    if (weekly.TotalHours > data.MaxWeeklyHours)
                    {
                        var weekEnd = weekly.WeekStartDate.AddDays(6);

                        // Get all dates in this week from existing shifts
                        var datesInWeek = shifts
                            .Where(s => s.CaregiverId == weekly.CaregiverId && s.WeekStartDate == weekly.WeekStartDate)
                            .Select(s => s.Date)
                            .Distinct()
                            .OrderBy(d => d);

                        // Create a conflict for each day in the week
                        foreach (var date in datesInWeek)
                        {
                            conflicts.Add(new ConflictResult
                            {
                                Type = ConflictType.ExceedsWeeklyHourLimit,
                                Description = $"Caregiver {data.CaregiverName} exceeds weekly limit for week {weekly.WeekStartDate:yyyy-MM-dd} to {weekEnd:yyyy-MM-dd}: " +
                                            $"{weekly.TotalHours:F1} hours scheduled (max: {data.MaxWeeklyHours})",
                                AffectedDate = date,
                                CaregiverName = data.CaregiverName,
                                Severity = "High"
                            });
                        }
                    }
                }
            }

            return conflicts;
        }
    }

    public static class RecurrenceMaterializer
    {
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





