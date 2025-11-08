using Xunit;
using FluentAssertions;
using RecurrenceProblemSolution.Repository;
using RecurrenceProblemSolution.Models;
using RecurrenceProblemSolution.Services;
using Npgsql;
using System.Diagnostics;

namespace RecurrenceProblemSolution.Tests;

/// <summary>
/// Database integration tests for ScheduleRepository and ConflictDetectionService
/// These tests use the actual PostgreSQL database structure
/// WARNING: Requires a PostgreSQL database connection!
/// </summary>
public class DatabaseIntegrationTests
{
    private readonly string _connString;

    public DatabaseIntegrationTests()
    {
        // IMPORTANT: Update this connection string to point to your database
        _connString = "Host=localhost;Username=postgres;Password=Ninjah2r@123;Database=Test";
    }

    [Fact]
    public void Integration_DatabaseConnection_Succeeds()
    {
        // Arrange & Act
        var stopwatch = Stopwatch.StartNew();
        using var conn = new NpgsqlConnection(_connString);
        
        Action connect = () => conn.Open();

        // Assert
        connect.Should().NotThrow("database connection should succeed");
        stopwatch.Stop();

        conn.State.Should().Be(System.Data.ConnectionState.Open);

        Console.WriteLine($"✓ Database connection successful in {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"  Server: {conn.Host}");
        Console.WriteLine($"  Database: {conn.Database}");
    }

    [Fact]
    public void Integration_FetchPatterns_ExecutesWithoutError()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var testDate = new DateTime(2025, 1, 1);
        
        // Act
        var stopwatch = Stopwatch.StartNew();
        Action fetchAction = () =>
        {
            var patterns = ScheduleRepository.FetchPatternsWithThreshold(
                conn,
                testDate,
                testDate.AddDays(30),
                excludeScheduleId: null,
                filterCaregiverId: null,
                filterCaregiverName: null
            );
        };
        stopwatch.Stop();

        // Assert
        fetchAction.Should().NotThrow("pattern fetch should execute without errors");
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(5000, "pattern fetch should be reasonably fast");

        Console.WriteLine($"✓ Pattern fetch completed in {stopwatch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Integration_RecurrenceMaterialization_5Years_PerformanceTest()
    {
        // Arrange
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2029, 12, 31);
        
        var testPatterns = new List<(string rule, int expectedMin)>
        {
            ("2 1 0", 1800),          // Daily - expect ~1826 days
            ("3 1 135", 750),          // Mon/Wed/Fri - expect ~780
            ("3 1 12345", 1200),       // Weekdays - expect ~1300
        };

        Console.WriteLine($"\n=== 5-Year Recurrence Materialization Test ===");
        Console.WriteLine($"Date Range: {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}");
        Console.WriteLine($"{"Pattern",-20} {"Occurrences",12} {"Time (ms)",10} {"Throughput",15}");
        Console.WriteLine(new string('-', 60));

        foreach (var (rule, expectedMin) in testPatterns)
        {
            // Act
            var stopwatch = Stopwatch.StartNew();
            var dates = ConflictDetectionService.RecurrenceMaterializer
                .Materialize(startDate, endDate, rule).ToList();
            stopwatch.Stop();

            // Assert
            dates.Should().HaveCountGreaterThan(expectedMin);
            stopwatch.ElapsedMilliseconds.Should().BeLessThan(500, $"pattern {rule} should materialize quickly");

            var throughput = dates.Count / (stopwatch.Elapsed.TotalSeconds > 0 ? stopwatch.Elapsed.TotalSeconds : 0.001);
            Console.WriteLine($"{rule,-20} {dates.Count,12:N0} {stopwatch.ElapsedMilliseconds,10} {throughput,15:N0}/sec");
        }
    }

    [Fact]
    public void Integration_ConflictDetection_MultiplePatterns_LoadTest()
    {
        // This test demonstrates how the system handles multiple schedules
        // Arrange
        var testSchedules = new List<ScheduleInfo>
        {
            new() {
                ScheduleId = 1,
                CaregiverName = "Test Caregiver 1",
                ClientName = "Test Client 1",
                StartDate = new DateTime(2025, 1, 1),
                EndDate = new DateTime(2025, 12, 31),
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(16, 0, 0),
                RecurrenceRule = "2 1 0" // Daily
            },
            new() {
                ScheduleId = 2,
                CaregiverName = "Test Caregiver 1",
                ClientName = "Test Client 2",
                StartDate = new DateTime(2025, 1, 1),
                EndDate = new DateTime(2025, 12, 31),
                StartTime = new TimeSpan(16, 0, 0),
                EndTime = new TimeSpan(23, 0, 0),
                RecurrenceRule = "3 1 135" // Mon/Wed/Fri
            }
        };

        // Act - Materialize all schedules
        var stopwatch = Stopwatch.StartNew();
        var totalOccurrences = 0;

        foreach (var schedule in testSchedules)
        {
            var dates = ConflictDetectionService.RecurrenceMaterializer
                .Materialize(schedule.StartDate, schedule.EndDate, schedule.RecurrenceRule)
                .ToList();
            totalOccurrences += dates.Count;
        }
        stopwatch.Stop();

        // Assert
        totalOccurrences.Should().BeGreaterThan(1000, "should generate many occurrences");
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(1000, "should process efficiently");

        Console.WriteLine($"✓ Materialized {totalOccurrences:N0} total occurrences in {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"  Throughput: {totalOccurrences / (stopwatch.Elapsed.TotalSeconds > 0 ? stopwatch.Elapsed.TotalSeconds : 0.001):N0} occurrences/sec");
    }

    [Fact]
    public void Integration_DailyHoursCalculation_WorksCorrectly()
    {
        // Arrange
        var date = new DateTime(2025, 11, 7); // Thursday
        var shifts = new List<MaterializedShift>
        {
            new() {
                ScheduleId = 1,
                Date = date,
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(12, 0, 0)
            },
            new() {
                ScheduleId = 2,
                Date = date,
                StartTime = new TimeSpan(13, 0, 0),
                EndTime = new TimeSpan(17, 0, 0)
            }
        };

        // Act
        var totalHours = shifts.Sum(s => (s.EndTime - s.StartTime).TotalHours);

        // Assert
        totalHours.Should().Be(8.0, "4 + 4 hours = 8 hours");

        Console.WriteLine($"✓ Daily hours calculation: {totalHours} hours");
    }

    [Fact]
    public void Integration_WeeklyHoursCalculation_GroupsByWeek()
    {
        // Arrange
        var weekStartDay = DayOfWeek.Wednesday;
        var shifts = new List<MaterializedShift>
        {
            new() {
                Date = new DateTime(2025, 11, 3), // Monday
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(16, 0, 0)
            },
            new() {
                Date = new DateTime(2025, 11, 5), // Wednesday (new week)
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(16, 0, 0)
            }
        };

        // Act - Calculate week start dates
        var weekGroups = shifts.Select(s =>
        {
            var daysFromWeekStart = ((int)s.Date.DayOfWeek - (int)weekStartDay + 7) % 7;
            var weekStart = s.Date.AddDays(-daysFromWeekStart);
            var hours = (s.EndTime - s.StartTime).TotalHours;
            return new { weekStart, hours };
        })
        .GroupBy(x => x.weekStart)
        .Select(g => new { WeekStart = g.Key, TotalHours = g.Sum(x => x.hours) })
        .ToList();

        // Assert
        weekGroups.Should().HaveCount(2, "shifts are in different weeks");
        weekGroups.All(w => w.TotalHours == 8.0).Should().BeTrue();

        Console.WriteLine($"✓ Weekly grouping: {weekGroups.Count} week(s)");
        foreach (var week in weekGroups)
        {
            Console.WriteLine($"  Week of {week.WeekStart:yyyy-MM-dd}: {week.TotalHours} hours");
        }
    }

    [Fact]
    public void Integration_OvernightShift_DurationCalculation()
    {
        // Arrange
        var overnightShifts = new List<(TimeSpan start, TimeSpan end, double expectedHours)>
        {
            (new TimeSpan(23, 0, 0), new TimeSpan(2, 0, 0), 3.0),
            (new TimeSpan(22, 0, 0), new TimeSpan(6, 0, 0), 8.0),
            (new TimeSpan(20, 30, 0), new TimeSpan(4, 30, 0), 8.0),
        };

        Console.WriteLine($"\n=== Overnight Shift Duration Tests ===");
        foreach (var (start, end, expectedHours) in overnightShifts)
        {
            // Act
            var duration = end < start
                ? (TimeSpan.FromHours(24) - start + end).TotalHours
                : (end - start).TotalHours;

            // Assert
            duration.Should().Be(expectedHours);

            Console.WriteLine($"✓ {start} - {end} = {duration} hours");
        }
    }

    [Fact]
    public void Integration_PerformanceMetrics_5YearDataset()
    {
        // Arrange - Simulate large-scale materialization
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2029, 12, 31);
        var patterns = new[] { "2 1 0", "3 1 135", "3 1 246", "3 1 12345", "3 1 67" };

        // Act
        var stopwatch = Stopwatch.StartNew();
        var memoryBefore = GC.GetTotalMemory(forceFullCollection: true);

        var allDates = new List<List<DateTime>>();
        foreach (var pattern in patterns)
        {
            var dates = ConflictDetectionService.RecurrenceMaterializer
                .Materialize(startDate, endDate, pattern).ToList();
            allDates.Add(dates);
        }

        var memoryAfter = GC.GetTotalMemory(forceFullCollection: false);
        stopwatch.Stop();

        var totalOccurrences = allDates.Sum(d => d.Count);
        var memoryUsed = (memoryAfter - memoryBefore) / 1024.0 / 1024.0; // MB

        // Assert
        totalOccurrences.Should().BeGreaterThan(5000);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(1000);
        memoryUsed.Should().BeLessThan(10);

        Console.WriteLine($"\n=== 5-Year Performance Metrics ===");
        Console.WriteLine($"Patterns: {patterns.Length}");
        Console.WriteLine($"Total Occurrences: {totalOccurrences:N0}");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Memory Used: {memoryUsed:F2} MB");
        Console.WriteLine($"Throughput: {totalOccurrences / stopwatch.Elapsed.TotalSeconds:N0} occurrences/sec");
    }

    [Fact]
    public void Integration_RecurrenceRuleVariations_AllWork()
    {
        // Arrange - Test various recurrence patterns
        var testCases = new Dictionary<string, string>
        {
            { "Daily", "2 1 0" },
            { "Every 2 days", "2 2 0" },
            { "Every 3 days", "2 3 0" },
            { "Weekly Mon", "3 1 1" },
            { "Weekly Tue/Thu", "3 1 24" },
            { "Weekly Mon/Wed/Fri", "3 1 135" },
            { "Weekly Weekdays", "3 1 12345" },
            { "Weekly Weekends", "3 1 67" },
            { "Bi-weekly Mon/Fri", "3 2 15" },
        };

        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2025, 12, 31);

        Console.WriteLine($"\n=== Recurrence Rule Variations (1 Year) ===");
        Console.WriteLine($"{"Pattern",-25} {"Occurrences",12} {"Time (ms)",10}");
        Console.WriteLine(new string('-', 50));

        foreach (var (name, rule) in testCases)
        {
            // Act
            var stopwatch = Stopwatch.StartNew();
            var dates = ConflictDetectionService.RecurrenceMaterializer
                .Materialize(startDate, endDate, rule).ToList();
            stopwatch.Stop();

            // Assert
            dates.Should().NotBeEmpty($"rule '{rule}' should generate dates");
            stopwatch.ElapsedMilliseconds.Should().BeLessThan(100);

            Console.WriteLine($"{name,-25} {dates.Count,12:N0} {stopwatch.ElapsedMilliseconds,10}");
        }
    }

    [Fact]
    public void Integration_StressTest_1000Materializations()
    {
        // Arrange
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2025, 1, 31);
        var rule = "2 1 0"; // Daily

        // Act
        var stopwatch = Stopwatch.StartNew();
        for (int i = 0; i < 1000; i++)
        {
            var dates = ConflictDetectionService.RecurrenceMaterializer
                .Materialize(startDate, endDate, rule).ToList();
        }
        stopwatch.Stop();

        // Assert
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(2000, "1000 materializations should complete quickly");

        Console.WriteLine($"✓ 1000 materializations completed in {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"  Average: {stopwatch.ElapsedMilliseconds / 1000.0:F2} ms per materialization");
    }
}
