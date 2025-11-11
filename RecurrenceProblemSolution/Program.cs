using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Npgsql;
using RecurrenceProblemSolution.Models;
using RecurrenceProblemSolution.Services;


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

    static void Main()
    {
       // IConfiguration configuration = new ConfigurationBuilder()
       //.AddUserSecrets<Program>() // Use the type of your Program class or any class in your assembly
       //.Build();
       // var dbPassword = configuration.GetSection("MySecret")["PGPASSWORD"];
       // // Use environment variable for password
        var connString = $"Host=localhost;Username=postgres;Password=Ninjah2r@123;Database=SimAvn";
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
    // INSERT FLOW - Delegated to InsertService
    static void InsertScheduleFlow(NpgsqlConnection conn)
    {
        InsertService.InsertScheduleFlow(conn);
    }


    // UPDATE FLOW
    static void UpdateScheduleFlow(NpgsqlConnection conn)
    {
        UpdateService.UpdateScheduleFlow(conn);
    }

    // DELETE FLOW - Delegated to DeleteService
    static void DeleteScheduleFlow(NpgsqlConnection conn)
    {
        DeleteService.DeleteScheduleFlow(conn);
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

}
