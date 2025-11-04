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

        // Detect conflicts using simplified approach - passing new task details for overlap checking
        var conflictResults = SimplifiedConflictDetector.DetectConflictsSimplified(
            conn,
            newSchedule.StartDate,
            newSchedule.EndDate,
            newCaregiverId.Value,
            excludeScheduleId: null,
            newStartTime: newSchedule.StartTime,
            newEndTime: newSchedule.EndTime,
            newRecurrenceRule: newSchedule.RecurrenceRule
        );
        
        // Convert to old format for display compatibility
        var conflicts = conflictResults.Select(c => new ScheduleConflict
        {
            Type = c.Type.ToString(),
            Description = c.Description,
            Date = c.AffectedDate ?? newSchedule.StartDate,
            Severity = c.Severity
        }).ToList();

        if (conflicts.Any())
        {
            Console.WriteLine($"\n⚠️  Found {conflicts.Count} potential conflicts:");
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
                    Console.WriteLine($"  {severityIcon} [{conflict.Type}] {conflict.Description}");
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

            Console.WriteLine("\n⚠️  Proceeding with conflicts ignored...");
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
                Console.WriteLine($"⚠️  Note: {conflicts.Count} conflicts were ignored as requested.");
            }
        }
        catch (Exception ex)
        {
            tran.Rollback();
            Console.WriteLine($"❌ Error: {ex.Message}");
        }
    }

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
        Console.Write("Enter schedule ID to delete: ");
        int scheduleId = int.Parse(Console.ReadLine()!);

        string sql = @"DELETE FROM schedule WHERE schedule_id = @id;";
        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);

        int rows = cmd.ExecuteNonQuery();
        Console.WriteLine(rows > 0 ? "🗑️ Schedule deleted." : "⚠️ Schedule not found.");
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

    static void InsertSchedulePattern(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId,
        DateTime startDate, DateTime endDate, string recurrenceRule)
    {
        string sql = @"
            INSERT INTO schedule_pattern (schedule_id, start_date, end_date, start_time, end_time, recurrence_rule)
            VALUES (@schedule_id, @start_date, @end_date, '08:00', '16:00', @recurrence_rule);
        ";

        using var cmd = new NpgsqlCommand(sql, conn, tran);
        cmd.Parameters.AddWithValue("@schedule_id", scheduleId);
        cmd.Parameters.AddWithValue("@start_date", startDate);
        cmd.Parameters.AddWithValue("@end_date", endDate);
        cmd.Parameters.AddWithValue("@recurrence_rule", recurrenceRule);

        cmd.ExecuteNonQuery();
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

    // CONFLICT DETECTION METHODS
    static List<ScheduleConflict> DetectConflictsForNewSchedule(NpgsqlConnection conn, NewScheduleRequest newSchedule)
    {
        // Start performance monitoring
        var stopwatch = Stopwatch.StartNew();
        var initialMemory = GC.GetTotalMemory(false);
        
        var conflicts = new List<ScheduleConflict>();

        // Materialize the new schedule to get all occurrence dates
        var newOccurrences = RecurrenceMaterializer.Materialize(
            newSchedule.StartDate, 
            newSchedule.EndDate, 
            newSchedule.RecurrenceRule);

        Console.WriteLine($"🔍 Starting conflict detection for {newOccurrences.Count} occurrences...");

        foreach (var occurrenceDate in newOccurrences)
        {
            // Check each type of conflict for this date
            conflicts.AddRange(CheckScheduleOverlap(conn, newSchedule, occurrenceDate));
            conflicts.AddRange(CheckCaregiverAvailability(conn, newSchedule, occurrenceDate));
            conflicts.AddRange(CheckCaregiverCompliance(conn, newSchedule, occurrenceDate));
            conflicts.AddRange(CheckHourLimits(conn, newSchedule, occurrenceDate));
            conflicts.AddRange(CheckClientPreferences(conn, newSchedule, occurrenceDate));
        }

        // Calculate performance metrics
        stopwatch.Stop();
        var finalMemory = GC.GetTotalMemory(false);
        var metrics = new PerformanceMetrics
        {
            ExecutionTimeMs = stopwatch.ElapsedMilliseconds,
            MemoryUsedBytes = Math.Max(0, finalMemory - initialMemory),
            TotalOccurrencesChecked = newOccurrences.Count,
            ConflictsFound = conflicts.Count,
            PhaseDescription = "Conflict Detection"
        };
        
        metrics.PrintMetrics();

        return conflicts;
    }

    static List<ScheduleConflict> CheckScheduleOverlap(NpgsqlConnection conn, NewScheduleRequest newSchedule, DateTime occurrenceDate)
    {
        var conflicts = new List<ScheduleConflict>();

        // Get existing schedules for the caregiver on this date
        string sql = @"
            SELECT c.client_name, sp.start_time, sp.end_time, cg.caregiver_name
            FROM schedule s
            JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
            JOIN client c ON s.client_id = c.client_id
            JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
            WHERE cg.caregiver_name = @caregiver_name
              AND sp.start_date <= @occurrence_date
              AND sp.end_date >= @occurrence_date;
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@caregiver_name", newSchedule.CaregiverName);
        cmd.Parameters.AddWithValue("@occurrence_date", occurrenceDate);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var existingStartTime = reader.GetTimeSpan(reader.GetOrdinal("start_time"));
            var existingEndTime = reader.GetTimeSpan(reader.GetOrdinal("end_time"));
            var existingClient = reader.GetString(reader.GetOrdinal("client_name"));

            // Check for overlap
            if (TimesOverlap(newSchedule.StartTime, newSchedule.EndTime, existingStartTime, existingEndTime))
            {
                conflicts.Add(new ScheduleConflict
                {
                    Type = "ScheduleOverlap",
                    Description = $"Caregiver {newSchedule.CaregiverName} already has a shift for {existingClient} from {existingStartTime:hh\\:mm} to {existingEndTime:hh\\:mm}",
                    Date = occurrenceDate,
                    CaregiverName = newSchedule.CaregiverName,
                    ClientName = newSchedule.ClientName,
                    Severity = "High"
                });
            }
        }

        return conflicts;
    }

    static List<ScheduleConflict> CheckCaregiverAvailability(NpgsqlConnection conn, NewScheduleRequest newSchedule, DateTime occurrenceDate)
    {
        var conflicts = new List<ScheduleConflict>();

        // Get caregiver unavailability from database
        string sql = @"
            SELECT cu.start_date, cu.end_date, cu.start_time, cu.end_time, cu.reason
            FROM caregiver_unavailability cu
            JOIN caregiver c ON cu.caregiver_id = c.caregiver_id
            WHERE c.caregiver_name = @caregiver_name 
              AND cu.is_approved = TRUE
              AND cu.end_date >= CURRENT_DATE
              AND @occurrence_date BETWEEN cu.start_date AND cu.end_date;
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@caregiver_name", newSchedule.CaregiverName);
        cmd.Parameters.AddWithValue("@occurrence_date", occurrenceDate.Date);
        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            string reason = reader.IsDBNull(reader.GetOrdinal("reason")) ? "Unavailable" : reader.GetString(reader.GetOrdinal("reason"));
            conflicts.Add(new ScheduleConflict
            {
                Type = "CaregiverNotAvailable",
                Description = $"Caregiver {newSchedule.CaregiverName} is unavailable ({reason})",
                Date = occurrenceDate,
                CaregiverName = newSchedule.CaregiverName,
                ClientName = newSchedule.ClientName,
                Severity = "Medium"
            });
        }

        return conflicts;
    }

    static List<ScheduleConflict> CheckCaregiverCompliance(NpgsqlConnection conn, NewScheduleRequest newSchedule, DateTime occurrenceDate)
    {
        var conflicts = new List<ScheduleConflict>();

        // Get caregiver profile from database
        var caregiverProfile = GetCaregiverProfile(conn, newSchedule.CaregiverName);

        if (caregiverProfile.LicenseExpiry.HasValue && occurrenceDate > caregiverProfile.LicenseExpiry.Value)
        {
            conflicts.Add(new ScheduleConflict
            {
                Type = "CaregiverComplianceExpired",
                Description = $"Caregiver license expired on {caregiverProfile.LicenseExpiry.Value:yyyy-MM-dd}",
                Date = occurrenceDate,
                CaregiverName = newSchedule.CaregiverName,
                ClientName = newSchedule.ClientName,
                Severity = "Critical"
            });
        }

        if (caregiverProfile.InsuranceExpiry.HasValue && occurrenceDate > caregiverProfile.InsuranceExpiry.Value)
        {
            conflicts.Add(new ScheduleConflict
            {
                Type = "CaregiverComplianceExpired",
                Description = $"Caregiver insurance expired on {caregiverProfile.InsuranceExpiry.Value:yyyy-MM-dd}",
                Date = occurrenceDate,
                CaregiverName = newSchedule.CaregiverName,
                ClientName = newSchedule.ClientName,
                Severity = "High"
            });
        }

        return conflicts;
    }

    static List<ScheduleConflict> CheckHourLimits(NpgsqlConnection conn, NewScheduleRequest newSchedule, DateTime occurrenceDate)
    {
        var conflicts = new List<ScheduleConflict>();

        // Calculate hours for this shift
        var shiftHours = (newSchedule.EndTime - newSchedule.StartTime).TotalHours;

        // Get caregiver's hour limits from database
        var caregiverProfile = GetCaregiverProfile(conn, newSchedule.CaregiverName);

        // Check daily limit
        if (shiftHours > caregiverProfile.MaxDailyHours)
        {
            conflicts.Add(new ScheduleConflict
            {
                Type = "ExceedsDailyHourLimit",
                Description = $"Shift duration ({shiftHours:F1}h) exceeds caregiver's daily limit ({caregiverProfile.MaxDailyHours}h)",
                Date = occurrenceDate,
                CaregiverName = newSchedule.CaregiverName,
                ClientName = newSchedule.ClientName,
                Severity = "Medium"
            });
        }

        // Check weekly limit (simplified - would need to get all shifts for the week)
        var weeklyHours = GetCaregiverWeeklyHours(conn, newSchedule.CaregiverName, occurrenceDate);
        if (weeklyHours + shiftHours > caregiverProfile.MaxWeeklyHours)
        {
            conflicts.Add(new ScheduleConflict
            {
                Type = "ExceedsWeeklyHourLimit",
                Description = $"Adding this shift would exceed weekly limit ({weeklyHours + shiftHours:F1}h > {caregiverProfile.MaxWeeklyHours}h)",
                Date = occurrenceDate,
                CaregiverName = newSchedule.CaregiverName,
                ClientName = newSchedule.ClientName,
                Severity = "Medium"
            });
        }

        return conflicts;
    }

    static List<ScheduleConflict> CheckClientPreferences(NpgsqlConnection conn, NewScheduleRequest newSchedule, DateTime occurrenceDate)
    {
        var conflicts = new List<ScheduleConflict>();

        // Get caregiver's not preferred clients from database
        var caregiverProfile = GetCaregiverProfile(conn, newSchedule.CaregiverName);

        if (caregiverProfile.NotPreferredClients.Contains(newSchedule.ClientName))
        {
            conflicts.Add(new ScheduleConflict
            {
                Type = "CaregiverNotPreferred",
                Description = $"Caregiver {newSchedule.CaregiverName} is marked as not preferred for client {newSchedule.ClientName}",
                Date = occurrenceDate,
                CaregiverName = newSchedule.CaregiverName,
                ClientName = newSchedule.ClientName,
                Severity = "Low"
            });
        }

        return conflicts;
    }

    // HELPER METHODS FOR CONFLICT DETECTION
    static bool TimesOverlap(TimeSpan start1, TimeSpan end1, TimeSpan start2, TimeSpan end2)
    {
        return start1 < end2 && start2 < end1;
    }

    static double GetCaregiverWeeklyHours(NpgsqlConnection conn, string caregiverName, DateTime targetDate)
    {
        // Get the start of the week (Monday)
        var startOfWeek = targetDate.AddDays(-(int)targetDate.DayOfWeek + 1);
        var endOfWeek = startOfWeek.AddDays(6);

        // This is a simplified implementation - in reality would query actual schedules
        // For demo purposes, return a random number
        var random = new Random(caregiverName.GetHashCode() + targetDate.DayOfYear);
        return random.NextDouble() * 40; // Random hours between 0-40
    }

    static CaregiverConstraints GetCaregiverProfile(NpgsqlConnection conn, string caregiverName)
    {
        string sql = @"
            SELECT 
                c.caregiver_id,
                c.caregiver_name,
                cc.max_daily_hours,
                cc.max_weekly_hours,
                cc.license_expiry,
                cc.insurance_expiry,
                cc.certification_expiry
            FROM caregiver c
            LEFT JOIN caregiver_constraints cc ON c.caregiver_id = cc.caregiver_id AND cc.is_active = TRUE
            WHERE c.caregiver_name = @caregiver_name AND c.is_active = TRUE;
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@caregiver_name", caregiverName);
        using var reader = cmd.ExecuteReader();

        if (reader.Read())
        {
            int caregiverId = reader.GetInt32(reader.GetOrdinal("caregiver_id"));
            
            var profile = new CaregiverConstraints
            {
                CaregiverName = reader.GetString(reader.GetOrdinal("caregiver_name")),
                MaxDailyHours = reader.IsDBNull(reader.GetOrdinal("max_daily_hours")) ? 8 : reader.GetInt32(reader.GetOrdinal("max_daily_hours")),
                MaxWeeklyHours = reader.IsDBNull(reader.GetOrdinal("max_weekly_hours")) ? 40 : reader.GetInt32(reader.GetOrdinal("max_weekly_hours")),
                LicenseExpiry = reader.IsDBNull(reader.GetOrdinal("license_expiry")) ? null : reader.GetDateTime(reader.GetOrdinal("license_expiry")),
                InsuranceExpiry = reader.IsDBNull(reader.GetOrdinal("insurance_expiry")) ? null : reader.GetDateTime(reader.GetOrdinal("insurance_expiry")),
                CertificationExpiry = reader.IsDBNull(reader.GetOrdinal("certification_expiry")) ? null : reader.GetDateTime(reader.GetOrdinal("certification_expiry"))
            };

            reader.Close();

            // Get unavailability periods
            profile.UnavailablePeriods = GetCaregiverUnavailability(conn, caregiverId);
            
            // Get not preferred clients
            profile.NotPreferredClients = GetNotPreferredClients(conn, caregiverId);

            return profile;
        }

        // Return default if caregiver not found
        return new CaregiverConstraints
        {
            CaregiverName = caregiverName,
            MaxDailyHours = 8,
            MaxWeeklyHours = 40,
            UnavailablePeriods = new List<UnavailabilityPeriod>(),
            NotPreferredClients = new List<string>()
        };
    }

    static List<UnavailabilityPeriod> GetCaregiverUnavailability(NpgsqlConnection conn, int caregiverId)
    {
        var unavailabilityPeriods = new List<UnavailabilityPeriod>();
        
        string sql = @"
            SELECT start_date, end_date, start_time, end_time, reason
            FROM caregiver_unavailability 
            WHERE caregiver_id = @caregiver_id 
              AND is_approved = TRUE
              AND end_date >= CURRENT_DATE
            ORDER BY start_date;
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@caregiver_id", caregiverId);
        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            unavailabilityPeriods.Add(new UnavailabilityPeriod
            {
                StartDate = reader.GetDateTime(reader.GetOrdinal("start_date")),
                EndDate = reader.GetDateTime(reader.GetOrdinal("end_date")),
                StartTime = reader.IsDBNull(reader.GetOrdinal("start_time")) ? null : reader.GetTimeSpan(reader.GetOrdinal("start_time")),
                EndTime = reader.IsDBNull(reader.GetOrdinal("end_time")) ? null : reader.GetTimeSpan(reader.GetOrdinal("end_time")),
                Reason = reader.IsDBNull(reader.GetOrdinal("reason")) ? string.Empty : reader.GetString(reader.GetOrdinal("reason"))
            });
        }

        return unavailabilityPeriods;
    }

    static List<string> GetNotPreferredClients(NpgsqlConnection conn, int caregiverId)
    {
        var notPreferredClients = new List<string>();
        
        string sql = @"
            SELECT c.client_name
            FROM caregiver_client_preferences ccp
            JOIN client c ON ccp.client_id = c.client_id
            WHERE ccp.caregiver_id = @caregiver_id 
              AND ccp.preference_type = 'NOT_PREFERRED';
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@caregiver_id", caregiverId);
        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            notPreferredClients.Add(reader.GetString(reader.GetOrdinal("client_name")));
        }

        return notPreferredClients;
    }

    static List<UnavailabilityPeriod> GetCaregiverUnavailability(string caregiverName)
    {
        // This method is kept for backward compatibility with test methods
        // In production, use GetCaregiverUnavailability(conn, caregiverId) instead
        return caregiverName.ToLower() switch
        {
            "ravi" => new List<UnavailabilityPeriod>
            {
                new() { StartDate = new DateTime(2025, 11, 15), EndDate = new DateTime(2025, 11, 17), Reason = "Personal leave" }
            },
            _ => new List<UnavailabilityPeriod>()
        };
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

    static void ShowScheduleDetails(NpgsqlConnection conn, int scheduleId)
    {
        Console.WriteLine($"\n=== Schedule {scheduleId} Details ===");
        
        string sql = @"
            SELECT s.*, c.client_name, sp.start_time, sp.end_time, cg.caregiver_name, sp.service_type, sp.recurrence_rule
            FROM schedule s
            JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
            JOIN client c ON s.client_id = c.client_id
            JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
            WHERE s.schedule_id = @id;
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        using var reader = cmd.ExecuteReader();

        if (reader.Read())
        {
            DateTime startDate = reader.GetDateTime(reader.GetOrdinal("start_date"));
            DateTime endDate = reader.GetDateTime(reader.GetOrdinal("end_date"));
            string rule = reader.GetString(reader.GetOrdinal("recurrence_rule"));
            
            Console.WriteLine($"Client: {reader.GetString(reader.GetOrdinal("client_name"))}");
            Console.WriteLine($"Caregiver: {reader.GetString(reader.GetOrdinal("caregiver_name"))}");
            string serviceType = reader.IsDBNull(reader.GetOrdinal("service_type")) ? "N/A" : reader.GetString(reader.GetOrdinal("service_type"));
            Console.WriteLine($"Service: {serviceType}");
            Console.WriteLine($"Time: {reader.GetTimeSpan(reader.GetOrdinal("start_time"))} - {reader.GetTimeSpan(reader.GetOrdinal("end_time"))}");
            Console.WriteLine($"Period: {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}");
            Console.WriteLine($"Recurrence: {rule}");

            reader.Close();

            // Show materialized occurrences
            var dates = RecurrenceMaterializer.Materialize(startDate, endDate, rule);
            Console.WriteLine("\nMaterialized Occurrences:");
            foreach (var date in dates.Take(10)) // Show first 10
            {
                Console.WriteLine($"  - {date:yyyy-MM-dd} ({date.DayOfWeek})");
            }
            if (dates.Count > 10)
            {
                Console.WriteLine($"  ... and {dates.Count - 10} more occurrences");
            }
        }
        else
        {
            Console.WriteLine("❌ Schedule not found.");
        }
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

    static void UpdateSchedulePattern(NpgsqlConnection conn, NpgsqlTransaction tran, int scheduleId,
        DateTime startDate, DateTime endDate, TimeSpan startTime, TimeSpan endTime,
        string caregiverName, string? serviceType, string recurrenceRule)
    {
        // Get caregiver ID from name
        int? caregiverId = GetCaregiverIdByName(conn, caregiverName);
        if (!caregiverId.HasValue)
        {
            throw new Exception($"Caregiver '{caregiverName}' not found in database");
        }

        // Update schedule table
        string updateScheduleSql = @"
            UPDATE schedule 
            SET start_date = @start_date, end_date = @end_date, modified_on = NOW()
            WHERE schedule_id = @id;
        ";

        using (var cmd = new NpgsqlCommand(updateScheduleSql, conn, tran))
        {
            cmd.Parameters.AddWithValue("@id", scheduleId);
            cmd.Parameters.AddWithValue("@start_date", startDate);
            cmd.Parameters.AddWithValue("@end_date", endDate);
            cmd.ExecuteNonQuery();
        }

        // Update schedule_pattern table
        string updatePatternSql = @"
            UPDATE schedule_pattern 
            SET start_date = @start_date, end_date = @end_date, start_time = @start_time, 
                end_time = @end_time, caregiver_id = @caregiver_id, service_type = @service_type,
                recurrence_rule = @recurrence_rule
            WHERE schedule_id = @id;
        ";

        using (var cmd = new NpgsqlCommand(updatePatternSql, conn, tran))
        {
            cmd.Parameters.AddWithValue("@id", scheduleId);
            cmd.Parameters.AddWithValue("@start_date", startDate);
            cmd.Parameters.AddWithValue("@end_date", endDate);
            cmd.Parameters.AddWithValue("@start_time", startTime);
            cmd.Parameters.AddWithValue("@end_time", endTime);
            cmd.Parameters.AddWithValue("@caregiver_id", caregiverId.Value);
            cmd.Parameters.AddWithValue("@service_type", serviceType ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@recurrence_rule", recurrenceRule);
            cmd.ExecuteNonQuery();
        }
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
            int? excludeScheduleId = null)
        {
            var patterns = new List<PatternData>();
            
            // Extend date range by WEEKLY_THRESHOLD_DAYS
            var extendedStartDate = taskStartDate.AddDays(-WEEKLY_THRESHOLD_DAYS);
            var extendedEndDate = taskEndDate.AddDays(WEEKLY_THRESHOLD_DAYS);
            
            Console.WriteLine($"📅 Fetching patterns from {extendedStartDate:yyyy-MM-dd} to {extendedEndDate:yyyy-MM-dd}");
            
            // Build SQL with conditional exclusion to avoid parameter type inference issues
            string sql;
            if (excludeScheduleId.HasValue)
            {
                sql = @"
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
                    WHERE sp.is_active = true
                      AND sp.start_date <= @extended_end_date
                      AND sp.end_date >= @extended_start_date
                      AND sp.schedule_id != @exclude_schedule_id
                    ORDER BY sp.start_date, sp.start_time;
                ";
            }
            else
            {
                sql = @"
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
                    WHERE sp.is_active = true
                      AND sp.start_date <= @extended_end_date
                      AND sp.end_date >= @extended_start_date
                    ORDER BY sp.start_date, sp.start_time;
                ";
            }
            
            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@extended_start_date", extendedStartDate);
            cmd.Parameters.AddWithValue("@extended_end_date", extendedEndDate);
            if (excludeScheduleId.HasValue)
            {
                cmd.Parameters.AddWithValue("@exclude_schedule_id", excludeScheduleId.Value);
            }
            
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
                
                string clientName = scheduleClientMap.TryGetValue(pattern.ScheduleId, out var name) 
                    ? name 
                    : "Unknown";
                
                // Debug output for first few patterns
                if (patternCount <= 3)
                {
                    Console.WriteLine($"   📋 Pattern {pattern.PatternId} (Schedule {pattern.ScheduleId}): " +
                                    $"Rule '{pattern.RecurrenceRule}' → {relevantOccurrences.Count} occurrences " +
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
            
            // ✨ CALCULATE CUMULATIVE HOURS as we materialize
            // Track cumulative daily and weekly hours for each shift
            var dailyHoursTracker = new Dictionary<(int caregiverId, DateTime date), double>();
            var weeklyHoursTracker = new Dictionary<(int caregiverId, DateTime weekStart), double>();
            
            foreach (var shift in shifts)
            {
                // Track and update daily hours
                var dailyKey = (shift.CaregiverId, shift.Date);
                if (!dailyHoursTracker.ContainsKey(dailyKey))
                    dailyHoursTracker[dailyKey] = 0;
                dailyHoursTracker[dailyKey] += shift.DurationHours;
                shift.CumulativeDailyHours = dailyHoursTracker[dailyKey]; // Set cumulative value
                
                // Track and update weekly hours
                var weeklyKey = (shift.CaregiverId, shift.WeekStartDate);
                if (!weeklyHoursTracker.ContainsKey(weeklyKey))
                    weeklyHoursTracker[weeklyKey] = 0;
                weeklyHoursTracker[weeklyKey] += shift.DurationHours;
                shift.CumulativeWeeklyHours = weeklyHoursTracker[weeklyKey]; // Set cumulative value
            }
            
            // Count shifts within actual task range vs extended range
            var taskRangeShifts = shifts.Count(s => s.Date >= rangeStart && s.Date <= rangeEnd);
            var extendedRangeShifts = shifts.Count - taskRangeShifts;
            
            Console.WriteLine($"   ✅ Materialized {shifts.Count} total shifts from {patterns.Count} pattern(s)");
            Console.WriteLine($"      • {taskRangeShifts} shifts in task date range");
            Console.WriteLine($"      • {extendedRangeShifts} shifts in extended range (for weekly calculations)");
            Console.WriteLine($"   📊 Shifts span {shifts.GroupBy(s => s.Date).Count()} unique days");
            Console.WriteLine($"   👥 Involving {shifts.GroupBy(s => s.CaregiverId).Count()} caregiver(s)");
            Console.WriteLine($"   ⏰ Cumulative hours calculated for each shift");
            
            return shifts;
        }
        
        // Helper: Calculate week start date based on configured week start day
        private static DateTime GetWeekStartDate(DateTime date, DayOfWeek weekStartDay)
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
            string? newRecurrenceRule = null)
        {
            var conflicts = new List<ConflictResult>();
            var stopwatch = Stopwatch.StartNew();
            var initialMemory = GC.GetTotalMemory(false);
            
            Console.WriteLine("\n" + new string('=', 70));
            Console.WriteLine("🔍 SIMPLIFIED CONFLICT DETECTION");
            Console.WriteLine(new string('=', 70));
            
            // STEP 1: Fetch patterns with threshold
            var patterns = FetchPatternsWithThreshold(conn, taskStartDate, taskEndDate, excludeScheduleId);
            
            // STEP 2: Fetch caregiver data
            var caregiverIds = patterns.Select(p => p.CaregiverId).Distinct().ToList();
            if (newCaregiverId.HasValue && !caregiverIds.Contains(newCaregiverId.Value))
            {
                caregiverIds.Add(newCaregiverId.Value);
            }
            
            var caregiverData = FetchCaregiverData(conn, caregiverIds);
            
            // STEP 3: Materialize and sort shifts (existing shifts only)
            var shifts = MaterializeAndSortShifts(conn, patterns, taskStartDate, taskEndDate);
            
            // STEP 4: If we have new task details, check for overlaps with existing shifts
            List<DateTime>? newTaskOccurrenceDates = null;
            if (newCaregiverId.HasValue && newStartTime.HasValue && newEndTime.HasValue)
            {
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
            }
            
            // Filter shifts for compliance and availability checks (only on new task dates)
            var shiftsToCheck = shifts;
            if (newTaskOccurrenceDates != null && newTaskOccurrenceDates.Any())
            {
                shiftsToCheck = shifts.Where(s => newTaskOccurrenceDates.Contains(s.Date)).ToList();
                Console.WriteLine($"   📅 Filtering compliance/availability to {newTaskOccurrenceDates.Count} dates where new task occurs");
            }
            
            // Compliance and availability checks (filtered to new task dates)
            conflicts.AddRange(CheckCaregiverCompliance(shiftsToCheck, caregiverData));
            conflicts.AddRange(CheckCaregiverAvailability(shiftsToCheck, caregiverData));
            
            // SIMPLIFIED HOUR TRACKING: Calculate hours as we materialize
            if (newTaskOccurrenceDates != null && newTaskOccurrenceDates.Any() && newCaregiverId.HasValue && newStartTime.HasValue && newEndTime.HasValue)
            {
                var newTaskDurationHours = (newEndTime.Value - newStartTime.Value).TotalHours;
                
                // Check daily/weekly limits with simplified tracking
                conflicts.AddRange(CheckDailyHourLimitsSimplified(
                    shifts, 
                    caregiverData, 
                    newTaskOccurrenceDates, 
                    newCaregiverId.Value, 
                    newTaskDurationHours
                ));
                
                conflicts.AddRange(CheckWeeklyHourLimitsSimplified(
                    shifts, 
                    caregiverData, 
                    newTaskOccurrenceDates, 
                    newCaregiverId.Value, 
                    newTaskDurationHours
                ));
            }
            else
            {
                // No new task, check existing shifts only
                conflicts.AddRange(CheckDailyHourLimitsSimplified(shifts, caregiverData));
                conflicts.AddRange(CheckWeeklyHourLimitsSimplified(shifts, caregiverData));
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
        private static List<ConflictResult> CheckNewTaskOverlaps(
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
        
        private static List<ConflictResult> CheckShiftOverlaps(List<MaterializedShift> shifts)
        {
            var conflicts = new List<ConflictResult>();
            
            // Group by caregiver and date to check for overlaps
            var groupedByCaregiverAndDate = shifts
                .GroupBy(s => new { s.CaregiverId, s.Date })
                .Where(g => g.Count() > 1);  // Only check dates with multiple shifts
            
            foreach (var group in groupedByCaregiverAndDate)
            {
                // Sort shifts by start time for this caregiver on this date
                var dailyShifts = group.OrderBy(s => s.StartTime).ToList();
                
                // Compare each shift with all subsequent shifts on the same day
                for (int i = 0; i < dailyShifts.Count; i++)
                {
                    var currentShift = dailyShifts[i];
                    
                    for (int j = i + 1; j < dailyShifts.Count; j++)
                    {
                        var otherShift = dailyShifts[j];
                        
                        // Check for overlap or adjacent times (no gap allowed)
                        // Overlap: current ends after other starts
                        // Adjacent: current ends exactly when other starts (e.g., 9:00-9:00)
                        if (currentShift.EndTime >= otherShift.StartTime)
                        {
                            string conflictType = currentShift.EndTime == otherShift.StartTime 
                                ? "adjacent (no break)" 
                                : "overlapping";
                            
                            conflicts.Add(new ConflictResult
                            {
                                Type = ConflictType.ScheduleOverlap,
                                Description = $"Caregiver {currentShift.CaregiverName} has {conflictType} shifts on {currentShift.Date:yyyy-MM-dd}: " +
                                            $"Shift 1: {currentShift.StartTime:hh\\:mm}-{currentShift.EndTime:hh\\:mm} " +
                                            $"(Schedule {currentShift.ScheduleId}, Client: {currentShift.ClientName}), " +
                                            $"Shift 2: {otherShift.StartTime:hh\\:mm}-{otherShift.EndTime:hh\\:mm} " +
                                            $"(Schedule {otherShift.ScheduleId}, Client: {otherShift.ClientName})",
                                AffectedDate = currentShift.Date,
                                CaregiverName = currentShift.CaregiverName,
                                ClientName = currentShift.ClientName,
                                Severity = "High"
                            });
                        }
                    }
                }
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

    // ========================================
    // LEGACY CONFLICT DETECTION SYSTEM
    // ========================================
    public static class ConflictDetectionEngine
    {
        private static BatchScheduleInfo LoadBatchScheduleInfo(NpgsqlConnection conn, ScheduleInfo schedule, UpdateRequest request)
        {
            var batchInfo = new BatchScheduleInfo { CaregiverName = schedule.CaregiverName };

            // Calculate 7-day window around affected dates
            var affectedDates = GetAffectedDates(schedule, request);
            batchInfo.WindowStart = affectedDates.Min().AddDays(-7);
            batchInfo.WindowEnd = affectedDates.Max().AddDays(7);

            string sql = @"
            WITH schedule_window AS (
                SELECT s.schedule_id, c.client_name, cg.caregiver_name,
                       s.start_date, s.end_date, sp.start_time, sp.end_time,
                       sp.recurrence_rule, sp.service_type
                FROM schedule s
                JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
                JOIN client c ON s.client_id = c.client_id
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE cg.caregiver_name = @caregiver_name
                  AND s.end_date >= @window_start 
                  AND s.start_date <= @window_end
                  AND s.schedule_id != @exclude_schedule_id
            ),
            caregiver_data AS (
                SELECT c.caregiver_id, c.caregiver_name,
                       cc.max_daily_hours, cc.max_weekly_hours,
                       cc.license_expiry, cc.insurance_expiry, cc.certification_expiry
                FROM caregiver c
                LEFT JOIN caregiver_constraints cc ON c.caregiver_id = cc.caregiver_id 
                    AND cc.is_active = true
                WHERE c.caregiver_name = @caregiver_name
            ),
            client_auth AS (
                SELECT ca.client_id, c.client_name,
                       ca.max_weekly_hours, ca.max_daily_hours,
                       ca.authorization_start, ca.authorization_end,
                       ca.total_authorized_hours
                FROM client_authorization ca
                JOIN client c ON ca.client_id = c.client_id
                WHERE ca.is_active = true
                  AND ca.authorization_end >= @window_start
            ),
            unavailability AS (
                SELECT cu.start_date, cu.end_date, cu.start_time, cu.end_time, cu.reason
                FROM caregiver_unavailability cu
                JOIN caregiver c ON cu.caregiver_id = c.caregiver_id
                WHERE c.caregiver_name = @caregiver_name
                  AND cu.is_approved = true
                  AND cu.end_date >= @window_start
                  AND cu.start_date <= @window_end
            )
            SELECT *
            FROM schedule_window, caregiver_data, client_auth, unavailability;
        ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@caregiver_name", schedule.CaregiverName);
            cmd.Parameters.AddWithValue("@window_start", batchInfo.WindowStart);
            cmd.Parameters.AddWithValue("@window_end", batchInfo.WindowEnd);
            cmd.Parameters.AddWithValue("@exclude_schedule_id", schedule.ScheduleId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                // Load nearby schedules
                batchInfo.NearbySchedules.Add(new ScheduleInfo
                {
                    ScheduleId = reader.GetInt32(reader.GetOrdinal("schedule_id")),
                    ClientName = reader.GetString(reader.GetOrdinal("client_name")),
                    CaregiverName = reader.GetString(reader.GetOrdinal("caregiver_name")),
                    StartDate = reader.GetDateTime(reader.GetOrdinal("start_date")),
                    EndDate = reader.GetDateTime(reader.GetOrdinal("end_date")),
                    StartTime = reader.GetTimeSpan(reader.GetOrdinal("start_time")),
                    EndTime = reader.GetTimeSpan(reader.GetOrdinal("end_time")),
                    RecurrenceRule = reader.GetString(reader.GetOrdinal("recurrence_rule")),
                    ServiceType = reader.IsDBNull(reader.GetOrdinal("service_type")) ? null : 
                                reader.GetString(reader.GetOrdinal("service_type"))
                });

                // Set caregiver constraints (if not already set)
                if (batchInfo.CaregiverConstraints.CaregiverName == string.Empty)
                {
                    batchInfo.CaregiverConstraints = new CaregiverConstraints
                    {
                        CaregiverName = reader.GetString(reader.GetOrdinal("caregiver_name")),
                        MaxDailyHours = reader.IsDBNull(reader.GetOrdinal("max_daily_hours")) ? 16 : 
                                       reader.GetInt32(reader.GetOrdinal("max_daily_hours")),
                        MaxWeeklyHours = reader.IsDBNull(reader.GetOrdinal("max_weekly_hours")) ? 60 : 
                                        reader.GetInt32(reader.GetOrdinal("max_weekly_hours")),
                        LicenseExpiry = reader.IsDBNull(reader.GetOrdinal("license_expiry")) ? null : 
                                       reader.GetDateTime(reader.GetOrdinal("license_expiry")),
                        InsuranceExpiry = reader.IsDBNull(reader.GetOrdinal("insurance_expiry")) ? null : 
                                         reader.GetDateTime(reader.GetOrdinal("insurance_expiry")),
                        CertificationExpiry = reader.IsDBNull(reader.GetOrdinal("certification_expiry")) ? null : 
                                        reader.GetDateTime(reader.GetOrdinal("certification_expiry"))
                    };
                }

                // Add client authorizations (if not already present)
                var clientAuth = new ClientAuthorization
                {
                    ClientName = reader.GetString(reader.GetOrdinal("client_name")),
                    MaxWeeklyHours = reader.IsDBNull(reader.GetOrdinal("max_weekly_hours")) ? 168 : 
                                    reader.GetInt32(reader.GetOrdinal("max_weekly_hours")),
                    MaxDailyHours = reader.IsDBNull(reader.GetOrdinal("max_daily_hours")) ? 24 : 
                                   reader.GetInt32(reader.GetOrdinal("max_daily_hours")),
                    TotalAuthorizedHours = reader.IsDBNull(reader.GetOrdinal("total_authorized_hours")) ? 0 : 
                                         reader.GetInt32(reader.GetOrdinal("total_authorized_hours")),
                    AuthorizationStart = reader.IsDBNull(reader.GetOrdinal("authorization_start")) ? DateTime.MinValue : 
                                       reader.GetDateTime(reader.GetOrdinal("authorization_start")),
                    AuthorizationEnd = reader.IsDBNull(reader.GetOrdinal("authorization_end")) ? DateTime.MaxValue : 
                                     reader.GetDateTime(reader.GetOrdinal("authorization_end"))
                };

                if (!batchInfo.ClientAuthorizations.Any(ca => ca.ClientName == clientAuth.ClientName))
                {
                    batchInfo.ClientAuthorizations.Add(clientAuth);
                }
            }

            return batchInfo;
        }

        public static List<ConflictResult> DetectAllConflicts(NpgsqlConnection conn, UpdateRequest request)
        {
            var stopwatch = Stopwatch.StartNew();
            var initialMemory = GC.GetTotalMemory(false);
            var conflicts = new List<ConflictResult>();

            // Get affected schedule info
            var scheduleInfo = GetScheduleInfo(conn, request.ScheduleId);
            if (scheduleInfo == null)
            {
                conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.ScheduleOverlap,
                    Description = "Schedule not found",
                    Severity = "High"
                });
                return conflicts;
            }

            // Simulate the update to get new schedule details
            var updatedSchedule = SimulateUpdate(scheduleInfo, request);
            
            // Load all batch data at once
            var batchInfo = LoadBatchScheduleInfo(conn, updatedSchedule, request);
            
            // Get affected dates for materialization
            var affectedDates = GetAffectedDates(updatedSchedule, request);
            Console.WriteLine($"🔍 Checking conflicts for {affectedDates.Count} dates in window {batchInfo.WindowStart:yyyy-MM-dd} to {batchInfo.WindowEnd:yyyy-MM-dd}");

            // Run all conflict checks using batch data
            foreach (var date in affectedDates)
            {
                // Check for schedule overlaps
                var dateOverlaps = batchInfo.NearbySchedules
                    .Where(s => s.StartDate <= date && s.EndDate >= date)
                    .Where(s => TimesOverlap(updatedSchedule.StartTime, updatedSchedule.EndTime, s.StartTime, s.EndTime));
                
                foreach (var overlap in dateOverlaps)
                {
                    conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.ScheduleOverlap,
                        Description = $"Schedule overlaps with {overlap.ClientName} ({overlap.StartTime:hh\\:mm}-{overlap.EndTime:hh\\:mm})",
                        AffectedDate = date,
                        CaregiverName = updatedSchedule.CaregiverName,
                        ClientName = overlap.ClientName,
                        Severity = "High"
                    });
                }

                // Check hours and other constraints
                CheckDailyHourLimits(updatedSchedule, date, batchInfo, conflicts);
                CheckWeeklyHourLimits(updatedSchedule, date, batchInfo, conflicts);
                CheckComplianceStatus(updatedSchedule, date, batchInfo.CaregiverConstraints, conflicts);
                CheckClientAuthorization(updatedSchedule, date, batchInfo.ClientAuthorizations, conflicts);
            }

            // Calculate performance metrics
            stopwatch.Stop();
            var finalMemory = GC.GetTotalMemory(false);
            var metrics = new PerformanceMetrics
            {
                ExecutionTimeMs = stopwatch.ElapsedMilliseconds,
                MemoryUsedBytes = Math.Max(0, finalMemory - initialMemory),
                TotalOccurrencesChecked = affectedDates.Count,
                ConflictsFound = conflicts.Count,
                PhaseDescription = "Batch Conflict Detection"
            };
            
            metrics.PrintMetrics();
            return conflicts;
        }

        private static ScheduleInfo GetScheduleInfo(NpgsqlConnection conn, int scheduleId)
        {
            string sql = @"
                SELECT s.schedule_id, c.client_name, cg.caregiver_name, s.start_date, s.end_date,
                       sp.start_time, sp.end_time, sp.recurrence_rule, sp.service_type
                FROM schedule s
                JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
                JOIN client c ON s.client_id = c.client_id
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE s.schedule_id = @id;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", scheduleId);
            using var reader = cmd.ExecuteReader();

            if (reader.Read())
            {
                return new ScheduleInfo
                {
                    ScheduleId = reader.GetInt32(reader.GetOrdinal("schedule_id")),
                    ClientName = reader.GetString(reader.GetOrdinal("client_name")),
                    CaregiverName = reader.GetString(reader.GetOrdinal("caregiver_name")),
                    StartDate = reader.GetDateTime(reader.GetOrdinal("start_date")),
                    EndDate = reader.GetDateTime(reader.GetOrdinal("end_date")),
                    StartTime = reader.GetTimeSpan(reader.GetOrdinal("start_time")),
                    EndTime = reader.GetTimeSpan(reader.GetOrdinal("end_time")),
                    RecurrenceRule = reader.GetString(reader.GetOrdinal("recurrence_rule")),
                    ServiceType = reader.IsDBNull(reader.GetOrdinal("service_type")) ? null : reader.GetString(reader.GetOrdinal("service_type"))
                };
            }

            return null;
        }

        private static ScheduleInfo SimulateUpdate(ScheduleInfo original, UpdateRequest request)
        {
            return new ScheduleInfo
            {
                ScheduleId = original.ScheduleId,
                ClientName = original.ClientName,
                CaregiverName = request.NewCaregiverName ?? original.CaregiverName,
                StartDate = original.StartDate,
                EndDate = original.EndDate,
                StartTime = request.NewStartTime ?? original.StartTime,
                EndTime = request.NewEndTime ?? original.EndTime,
                RecurrenceRule = original.RecurrenceRule,
                ServiceType = request.NewServiceType ?? original.ServiceType
            };
        }

        private static List<ConflictResult> CheckScheduleOverlaps(NpgsqlConnection conn, ScheduleInfo updatedSchedule, UpdateRequest request)
        {
            var conflicts = new List<ConflictResult>();
            
            // Get materialized dates for the updated schedule
            var affectedDates = GetAffectedDates(updatedSchedule, request);
            
            foreach (var date in affectedDates)
            {
                // Check for overlapping schedules on this date
                var overlaps = FindOverlappingSchedules(conn, updatedSchedule.CaregiverName, 
                    date, updatedSchedule.StartTime, updatedSchedule.EndTime, updatedSchedule.ScheduleId);
                
                foreach (var overlap in overlaps)
                {
                    conflicts.Add(new ConflictResult
                    {
                        Type = ConflictType.ScheduleOverlap,
                        Description = $"Caregiver {updatedSchedule.CaregiverName} has overlapping schedule with client {overlap.ClientName} from {overlap.StartTime:hh\\:mm} to {overlap.EndTime:hh\\:mm}",
                        AffectedDate = date,
                        CaregiverName = updatedSchedule.CaregiverName,
                        ClientName = overlap.ClientName,
                        Severity = "High"
                    });
                }
            }
            
            return conflicts;
        }

        private static List<DateTime> GetAffectedDates(ScheduleInfo schedule, UpdateRequest request)
        {
            var allDates = RecurrenceMaterializer.Materialize(schedule.StartDate, schedule.EndDate, schedule.RecurrenceRule);
            
            switch (request.UpdateType)
            {
                case 1: // This Only
                    return allDates.Where(d => d.Date == request.OccurrenceDate.Date).ToList();
                case 2: // This and Forward
                    return allDates.Where(d => d >= request.OccurrenceDate).ToList();
                case 3: // All
                default:
                    return allDates;
            }
        }

        private static List<ScheduleInfo> FindOverlappingSchedules(NpgsqlConnection conn, string caregiverName, 
            DateTime date, TimeSpan startTime, TimeSpan endTime, int excludeScheduleId)
        {
            var overlapping = new List<ScheduleInfo>();
            
            string sql = @"
                SELECT s.schedule_id, c.client_name, cg.caregiver_name, s.start_date, s.end_date,
                       sp.start_time, sp.end_time, sp.recurrence_rule
                FROM schedule s
                JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
                JOIN client c ON s.client_id = c.client_id
                JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
                WHERE cg.caregiver_name = @caregiver_name
                  AND s.schedule_id != @exclude_id
                  AND s.start_date <= @check_date
                  AND s.end_date >= @check_date;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@caregiver_name", caregiverName);
            cmd.Parameters.AddWithValue("@exclude_id", excludeScheduleId);
            cmd.Parameters.AddWithValue("@check_date", date);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var existingSchedule = new ScheduleInfo
                {
                    ScheduleId = reader.GetInt32(reader.GetOrdinal("schedule_id")),
                    ClientName = reader.GetString(reader.GetOrdinal("client_name")),
                    CaregiverName = reader.GetString(reader.GetOrdinal("caregiver_name")),
                    StartDate = reader.GetDateTime(reader.GetOrdinal("start_date")),
                    EndDate = reader.GetDateTime(reader.GetOrdinal("end_date")),
                    StartTime = reader.GetTimeSpan(reader.GetOrdinal("start_time")),
                    EndTime = reader.GetTimeSpan(reader.GetOrdinal("end_time")),
                    RecurrenceRule = reader.GetString(reader.GetOrdinal("recurrence_rule"))
                };

                // Check if this schedule actually occurs on the specified date
                var existingDates = RecurrenceMaterializer.Materialize(
                    existingSchedule.StartDate, existingSchedule.EndDate, existingSchedule.RecurrenceRule);
                
                if (existingDates.Any(d => d.Date == date.Date))
                {
                    // Check for time overlap
                    if (TimePeriodsOverlap(startTime, endTime, existingSchedule.StartTime, existingSchedule.EndTime))
                    {
                        overlapping.Add(existingSchedule);
                    }
                }
            }

            return overlapping;
        }

        private static bool TimePeriodsOverlap(TimeSpan start1, TimeSpan end1, TimeSpan start2, TimeSpan end2)
        {
            return start1 < end2 && start2 < end1;
        }

        private static double GetCaregiverWeeklyHours(NpgsqlConnection conn, string caregiverName, DateTime targetDate)
        {
            // Get the start of the week (Monday)
            var startOfWeek = targetDate.AddDays(-(int)targetDate.DayOfWeek + 1);
            var endOfWeek = startOfWeek.AddDays(6);

            // This is a simplified implementation - in reality would query actual schedules
            // For demo purposes, return a random number
            var random = new Random(caregiverName.GetHashCode() + targetDate.DayOfYear);
            return random.NextDouble() * 40; // Random hours between 0-40
        }

        private static CaregiverConstraints GetCaregiverProfile(NpgsqlConnection conn, string caregiverName)
        {
            string sql = @"
            SELECT 
                c.caregiver_id,
                c.caregiver_name,
                cc.max_daily_hours,
                cc.max_weekly_hours,
                cc.license_expiry,
                cc.insurance_expiry,
                cc.certification_expiry
            FROM caregiver c
            LEFT JOIN caregiver_constraints cc ON c.caregiver_id = cc.caregiver_id AND cc.is_active = TRUE
            WHERE c.caregiver_name = @caregiver_name AND c.is_active = TRUE;
        ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@caregiver_name", caregiverName);
            using var reader = cmd.ExecuteReader();

            if (reader.Read())
            {
                int caregiverId = reader.GetInt32(reader.GetOrdinal("caregiver_id"));
                
                var profile = new CaregiverConstraints
                {
                    CaregiverName = reader.GetString(reader.GetOrdinal("caregiver_name")),
                    MaxDailyHours = reader.IsDBNull(reader.GetOrdinal("max_daily_hours")) ? 8 : reader.GetInt32(reader.GetOrdinal("max_daily_hours")),
                    MaxWeeklyHours = reader.IsDBNull(reader.GetOrdinal("max_weekly_hours")) ? 40 : reader.GetInt32(reader.GetOrdinal("max_weekly_hours")),
                    LicenseExpiry = reader.IsDBNull(reader.GetOrdinal("license_expiry")) ? null : reader.GetDateTime(reader.GetOrdinal("license_expiry")),
                    InsuranceExpiry = reader.IsDBNull(reader.GetOrdinal("insurance_expiry")) ? null : reader.GetDateTime(reader.GetOrdinal("insurance_expiry")),
                    CertificationExpiry = reader.IsDBNull(reader.GetOrdinal("certification_expiry")) ? null : reader.GetDateTime(reader.GetOrdinal("certification_expiry"))
                };

                reader.Close();

                // Get unavailability periods
                profile.UnavailablePeriods = GetCaregiverUnavailability(conn, caregiverId);
                
                // Get not preferred clients
                profile.NotPreferredClients = GetNotPreferredClients(conn, caregiverId);

                return profile;
            }

            // Return default if caregiver not found
            return new CaregiverConstraints
            {
                CaregiverName = caregiverName,
                MaxDailyHours = 8,
                MaxWeeklyHours = 40,
                UnavailablePeriods = new List<UnavailabilityPeriod>(),
                NotPreferredClients = new List<string>()
            };
        }

        static List<UnavailabilityPeriod> GetCaregiverUnavailability(NpgsqlConnection conn, int caregiverId)
        {
            var unavailabilityPeriods = new List<UnavailabilityPeriod>();
            
            string sql = @"
                SELECT start_date, end_date, start_time, end_time, reason
                FROM caregiver_unavailability 
                WHERE caregiver_id = @caregiver_id 
                  AND is_approved = TRUE
                  AND end_date >= CURRENT_DATE
                ORDER BY start_date;
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@caregiver_id", caregiverId);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                unavailabilityPeriods.Add(new UnavailabilityPeriod
                {
                    StartDate = reader.GetDateTime(reader.GetOrdinal("start_date")),
                    EndDate = reader.GetDateTime(reader.GetOrdinal("end_date")),
                    StartTime = reader.IsDBNull(reader.GetOrdinal("start_time")) ? null : reader.GetTimeSpan(reader.GetOrdinal("start_time")),
                    EndTime = reader.IsDBNull(reader.GetOrdinal("end_time")) ? null : reader.GetTimeSpan(reader.GetOrdinal("end_time")),
                    Reason = reader.IsDBNull(reader.GetOrdinal("reason")) ? string.Empty : reader.GetString(reader.GetOrdinal("reason"))
                });
            }

            return unavailabilityPeriods;
        }

        static List<string> GetNotPreferredClients(NpgsqlConnection conn, int caregiverId)
        {
            var notPreferredClients = new List<string>();
            
            string sql = @"
                SELECT c.client_name
                FROM caregiver_client_preferences ccp
                JOIN client c ON ccp.client_id = c.client_id
                WHERE ccp.caregiver_id = @caregiver_id 
                  AND ccp.preference_type = 'NOT_PREFERRED';
            ";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@caregiver_id", caregiverId);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                notPreferredClients.Add(reader.GetString(reader.GetOrdinal("client_name")));
            }

            return notPreferredClients;
        }

        static List<UnavailabilityPeriod> GetCaregiverUnavailability(string caregiverName)
        {
            // This method is kept for backward compatibility with test methods
            // In production, use GetCaregiverUnavailability(conn, caregiverId) instead
            return caregiverName.ToLower() switch
            {
                "ravi" => new List<UnavailabilityPeriod>
                {
                    new() { StartDate = new DateTime(2025, 11, 15), EndDate = new DateTime(2025, 11, 17), Reason = "Personal leave" }
                },
                _ => new List<UnavailabilityPeriod>()
            };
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

        // Batch helpers (used by DetectAllConflicts)
        private static void CheckDailyHourLimits(ScheduleInfo schedule, DateTime date, BatchScheduleInfo batchInfo, List<ConflictResult> conflicts)
        {
            // base schedule hours
            var dailyHours = (schedule.EndTime - schedule.StartTime).TotalHours;

            // Sum hours for other schedules occurring on the same date
            dailyHours += batchInfo.NearbySchedules
                .Where(s => s.StartDate <= date && s.EndDate >= date)
                .Sum(s => (s.EndTime - s.StartTime).TotalHours);

            if (dailyHours > batchInfo.CaregiverConstraints.MaxDailyHours)
            {
                conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.ExceedsDailyHourLimit,
                    Description = $"Daily hours ({dailyHours:F1}) exceed limit of {batchInfo.CaregiverConstraints.MaxDailyHours}",
                    AffectedDate = date,
                    CaregiverName = schedule.CaregiverName,
                    Severity = "High"
                });
            }
        }

        private static void CheckWeeklyHourLimits(ScheduleInfo schedule, DateTime date, BatchScheduleInfo batchInfo, List<ConflictResult> conflicts)
        {
            // Determine week range (Monday..Sunday)
            var weekStart = date.AddDays(-(int)date.DayOfWeek + 1);
            var weekEnd = weekStart.AddDays(6);

            var weeklyHours = (schedule.EndTime - schedule.StartTime).TotalHours;

            // Sum hours for schedules that intersect the week
            weeklyHours += batchInfo.NearbySchedules
                .Where(s => s.StartDate <= weekEnd && s.EndDate >= weekStart)
                .Sum(s => (s.EndTime - s.StartTime).TotalHours);

            if (weeklyHours > batchInfo.CaregiverConstraints.MaxWeeklyHours)
            {
                conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.ExceedsWeeklyHourLimit,
                    Description = $"Weekly hours ({weeklyHours:F1}) exceed limit of {batchInfo.CaregiverConstraints.MaxWeeklyHours}",
                    AffectedDate = date,
                    CaregiverName = schedule.CaregiverName,
                    Severity = "High"
                });
            }
        }

        private static void CheckComplianceStatus(ScheduleInfo schedule, DateTime date, CaregiverConstraints constraints, List<ConflictResult> conflicts)
        {
            if (constraints.LicenseExpiry.HasValue && date > constraints.LicenseExpiry.Value)
            {
                conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.CaregiverComplianceExpired,
                    Description = $"License expires on {constraints.LicenseExpiry.Value:yyyy-MM-dd}",
                    AffectedDate = date,
                    CaregiverName = schedule.CaregiverName,
                    Severity = "Critical"
                });
            }

            if (constraints.InsuranceExpiry.HasValue && date > constraints.InsuranceExpiry.Value)
            {
                conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.CaregiverComplianceExpired,
                    Description = $"Insurance expires on {constraints.InsuranceExpiry.Value:yyyy-MM-dd}",
                    AffectedDate = date,
                    CaregiverName = schedule.CaregiverName,
                    Severity = "High"
                });
            }
        }

        private static void CheckClientAuthorization(ScheduleInfo schedule, DateTime date, List<ClientAuthorization> authorizations, List<ConflictResult> conflicts)
        {
            var auth = authorizations.FirstOrDefault(a => a.ClientName == schedule.ClientName);
            if (auth == null) return;

            if (date < auth.AuthorizationStart || date > auth.AuthorizationEnd)
            {
                conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.AuthorizationLimitExceeded,
                    Description = $"Date outside authorization period ({auth.AuthorizationStart:yyyy-MM-dd} to {auth.AuthorizationEnd:yyyy-MM-dd})",
                    AffectedDate = date,
                    CaregiverName = schedule.CaregiverName,
                    ClientName = schedule.ClientName,
                    Severity = "High"
                });
            }

            var scheduleHours = (schedule.EndTime - schedule.StartTime).TotalHours;
            if (scheduleHours > auth.MaxDailyHours)
            {
                conflicts.Add(new ConflictResult
                {
                    Type = ConflictType.AuthorizationLimitExceeded,
                    Description = $"Hours ({scheduleHours:F1}) exceed client's daily limit ({auth.MaxDailyHours})",
                    AffectedDate = date,
                    CaregiverName = schedule.CaregiverName,
                    ClientName = schedule.ClientName,
                    Severity = "High"
                });
            }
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
