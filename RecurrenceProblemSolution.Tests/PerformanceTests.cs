using Xunit;
using FluentAssertions;
using RecurrenceProblemSolution.Services;
using System.Diagnostics;

namespace RecurrenceProblemSolution.Tests;

/// <summary>
/// Performance and stress tests for large-scale schedules
/// Tests memory usage, speed, and scalability
/// </summary>
public class PerformanceTests
{
    [Fact]
    public void Performance_OneYear_DailySchedule_CompletesQuickly()
    {
        // Arrange
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2025, 12, 31);
        var recurrenceRule = "2 1 0"; // Daily
        
        var stopwatch = Stopwatch.StartNew();
        var memoryBefore = GC.GetTotalMemory(forceFullCollection: true);

        // Act
        var dates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();
        
        stopwatch.Stop();
        var memoryAfter = GC.GetTotalMemory(forceFullCollection: false);
        var memoryUsed = (memoryAfter - memoryBefore) / 1024.0; // KB

        // Assert
        dates.Should().HaveCount(365); // 2025 is not a leap year
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(100, "should complete in under 100ms");
        memoryUsed.Should().BeLessThan(500, "should use less than 500KB for 365 dates");

        // Output metrics
        Console.WriteLine($"=== Performance Metrics - 1 Year Daily ===");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Memory Used: {memoryUsed:F1} KB");
        Console.WriteLine($"Occurrences: {dates.Count}");
        Console.WriteLine($"Throughput: {dates.Count / (stopwatch.ElapsedMilliseconds / 1000.0):F0} dates/sec");
    }

    [Fact]
    public void Performance_FiveYears_DailySchedule_HandlesLargeDataset()
    {
        // Arrange
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2029, 12, 31);
        var recurrenceRule = "2 1 0"; // Daily for 5 years
        
        var stopwatch = Stopwatch.StartNew();
        var memoryBefore = GC.GetTotalMemory(forceFullCollection: true);

        // Act
        var dates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();
        
        stopwatch.Stop();
        var memoryAfter = GC.GetTotalMemory(forceFullCollection: false);
        var memoryUsed = (memoryAfter - memoryBefore) / 1024.0; // KB

        // Assert
        dates.Should().HaveCount(1826); // 5 years with 1 leap year (2028)
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(500, "should complete in under 500ms");
        memoryUsed.Should().BeLessThan(2000, "should use less than 2MB for 5 years");

        // Output metrics
        Console.WriteLine($"\n=== Performance Metrics - 5 Years Daily ===");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Memory Used: {memoryUsed:F1} KB");
        Console.WriteLine($"Occurrences: {dates.Count}");
        Console.WriteLine($"Throughput: {dates.Count / (stopwatch.ElapsedMilliseconds / 1000.0):F0} dates/sec");
    }

    [Fact]
    public void Performance_FiveYears_WeeklyComplex_HandlesLargeDataset()
    {
        // Arrange
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2029, 12, 31);
        var recurrenceRule = "3 1 135"; // Weekly Mon/Wed/Fri for 5 years
        
        var stopwatch = Stopwatch.StartNew();
        var memoryBefore = GC.GetTotalMemory(forceFullCollection: true);

        // Act
        var dates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();
        
        stopwatch.Stop();
        var memoryAfter = GC.GetTotalMemory(forceFullCollection: false);
        var memoryUsed = (memoryAfter - memoryBefore) / 1024.0; // KB

        // Assert
        // 5 years ≈ 260 weeks × 3 days = 780 dates
        dates.Should().HaveCountGreaterThan(750);
        dates.Should().HaveCountLessThan(800);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(300, "should complete in under 300ms");

        // Output metrics
        Console.WriteLine($"\n=== Performance Metrics - 5 Years Weekly (Mon/Wed/Fri) ===");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Memory Used: {memoryUsed:F1} KB");
        Console.WriteLine($"Occurrences: {dates.Count}");
        Console.WriteLine($"Throughput: {dates.Count / (stopwatch.ElapsedMilliseconds / 1000.0):F0} dates/sec");
    }

    [Fact]
    public void Stress_MultiplePatterns_SimulateTenPatternsPerDay()
    {
        // Arrange - Simulate 10 different caregivers with daily schedules for 1 year
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2025, 12, 31);
        var patterns = new List<string>
        {
            "2 1 0", // Daily
            "3 1 135", // Mon/Wed/Fri
            "3 1 246", // Tue/Thu/Sat
            "3 1 7", // Sunday only
            "2 2 0", // Every 2 days
            "3 1 12345", // Weekdays
            "3 1 67", // Weekends
            "3 2 135", // Bi-weekly Mon/Wed/Fri
            "2 3 0", // Every 3 days
            "3 1 1357" // Mon/Wed/Fri/Sun
        };

        var stopwatch = Stopwatch.StartNew();
        var memoryBefore = GC.GetTotalMemory(forceFullCollection: true);
        var allDates = new List<List<DateTime>>();

        // Act - Materialize all 10 patterns
        foreach (var pattern in patterns)
        {
            var dates = ConflictDetectionService.RecurrenceMaterializer
                .Materialize(startDate, endDate, pattern).ToList();
            allDates.Add(dates);
        }
        
        stopwatch.Stop();
        var memoryAfter = GC.GetTotalMemory(forceFullCollection: false);
        var memoryUsed = (memoryAfter - memoryBefore) / 1024.0; // KB

        // Assert
        var totalOccurrences = allDates.Sum(d => d.Count);
        totalOccurrences.Should().BeGreaterThan(1500, "10 patterns should generate significant occurrences");
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(1000, "should process 10 patterns in under 1 second");

        // Output metrics
        Console.WriteLine($"\n=== Stress Test - 10 Patterns Per Day (1 Year) ===");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Memory Used: {memoryUsed:F1} KB");
        Console.WriteLine($"Total Patterns: {patterns.Count}");
        Console.WriteLine($"Total Occurrences: {totalOccurrences}");
        Console.WriteLine($"Avg Occurrences/Pattern: {totalOccurrences / patterns.Count}");
        Console.WriteLine($"Throughput: {totalOccurrences / (stopwatch.ElapsedMilliseconds / 1000.0):F0} dates/sec");
    }

    [Fact]
    public void Stress_FiveYears_TenPatternsPerDay_ExtremeLargeScale()
    {
        // Arrange - 10 patterns × 5 years = ~18,250 total patterns
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2029, 12, 31);
        var patterns = new List<string>
        {
            "2 1 0", // Daily
            "3 1 135", // Mon/Wed/Fri
            "3 1 246", // Tue/Thu/Sat
            "3 1 7", // Sunday only
            "2 2 0", // Every 2 days
            "3 1 12345", // Weekdays
            "3 1 67", // Weekends
            "3 2 135", // Bi-weekly Mon/Wed/Fri
            "2 3 0", // Every 3 days
            "3 1 1357" // Mon/Wed/Fri/Sun
        };

        var stopwatch = Stopwatch.StartNew();
        var memoryBefore = GC.GetTotalMemory(forceFullCollection: true);
        var allDates = new List<List<DateTime>>();

        // Act - Materialize all 10 patterns for 5 years
        foreach (var pattern in patterns)
        {
            var dates = ConflictDetectionService.RecurrenceMaterializer
                .Materialize(startDate, endDate, pattern).ToList();
            allDates.Add(dates);
        }
        
        stopwatch.Stop();
        var memoryAfter = GC.GetTotalMemory(forceFullCollection: false);
        var memoryUsed = (memoryAfter - memoryBefore) / 1024.0 / 1024.0; // MB

        // Assert
        var totalOccurrences = allDates.Sum(d => d.Count);
        totalOccurrences.Should().BeGreaterThan(8000, "10 patterns over 5 years should generate 8k+ occurrences");
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(5000, "should process in under 5 seconds");
        memoryUsed.Should().BeLessThan(50, "should use less than 50MB");

        // Output detailed metrics
        Console.WriteLine($"\n=== EXTREME STRESS TEST - 10 Patterns × 5 Years ===");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms ({stopwatch.Elapsed.TotalSeconds:F2} seconds)");
        Console.WriteLine($"Memory Used: {memoryUsed:F2} MB");
        Console.WriteLine($"Total Patterns: {patterns.Count}");
        Console.WriteLine($"Total Occurrences: {totalOccurrences:N0}");
        Console.WriteLine($"Avg Occurrences/Pattern: {totalOccurrences / patterns.Count:N0}");
        Console.WriteLine($"Throughput: {totalOccurrences / stopwatch.Elapsed.TotalSeconds:F0} occurrences/sec");
        Console.WriteLine($"Memory/Occurrence: {(memoryUsed * 1024) / totalOccurrences:F2} KB");
        
        // Per-pattern breakdown
        Console.WriteLine($"\n--- Per-Pattern Breakdown ---");
        for (int i = 0; i < patterns.Count; i++)
        {
            Console.WriteLine($"Pattern {i + 1} ({patterns[i]}): {allDates[i].Count:N0} occurrences");
        }
    }

    [Fact]
    public void Performance_HourCalculations_LargeDataset()
    {
        // Arrange - Simulate calculating hours for 1000 shifts
        var shifts = Enumerable.Range(0, 1000).Select(i => new
        {
            StartTime = TimeSpan.Parse("09:00"),
            EndTime = TimeSpan.Parse("17:00")
        }).ToList();

        var stopwatch = Stopwatch.StartNew();

        // Act
        var totalHours = shifts.Sum(s => (s.EndTime - s.StartTime).TotalHours);

        stopwatch.Stop();

        // Assert
        totalHours.Should().Be(8000.0); // 1000 shifts × 8 hours
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(50, "should calculate 1000 hours in under 50ms");

        Console.WriteLine($"\n=== Performance - Hour Calculations ===");
        Console.WriteLine($"Shifts Processed: 1,000");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Total Hours: {totalHours:N0}");
        Console.WriteLine($"Throughput: {1000 / (stopwatch.ElapsedMilliseconds / 1000.0):F0} shifts/sec");
    }

    [Fact]
    public void Performance_OvernightShifts_MassCalculation()
    {
        // Arrange - 500 overnight shifts
        var overnightShifts = Enumerable.Range(0, 500).Select(i => new
        {
            StartTime = TimeSpan.Parse("23:00"),
            EndTime = TimeSpan.Parse("02:00")
        }).ToList();

        var stopwatch = Stopwatch.StartNew();

        // Act
        var totalHours = overnightShifts.Sum(s =>
        {
            var duration = s.EndTime < s.StartTime
                ? (TimeSpan.FromHours(24) - s.StartTime + s.EndTime).TotalHours
                : (s.EndTime - s.StartTime).TotalHours;
            return duration;
        });

        stopwatch.Stop();

        // Assert
        totalHours.Should().Be(1500.0); // 500 shifts × 3 hours
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(50);

        Console.WriteLine($"\n=== Performance - Overnight Shift Calculations ===");
        Console.WriteLine($"Overnight Shifts: 500");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Total Hours: {totalHours:N0}");
    }

    [Fact]
    public void Memory_DateList_VerifyEfficiency()
    {
        // Arrange
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2029, 12, 31);
        
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var memoryBefore = GC.GetTotalMemory(forceFullCollection: true);

        // Act - Store 5 years of daily dates
        var dates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, "2 1 0").ToList();
        
        var memoryAfter = GC.GetTotalMemory(forceFullCollection: false);
        var memoryUsedPerDate = (memoryAfter - memoryBefore) / (double)dates.Count;

        // Assert
        dates.Should().HaveCount(1826);
        memoryUsedPerDate.Should().BeLessThan(100, "each DateTime should use less than 100 bytes including list overhead");

        Console.WriteLine($"\n=== Memory Efficiency - DateTime Storage ===");
        Console.WriteLine($"Total Dates: {dates.Count:N0}");
        Console.WriteLine($"Total Memory: {(memoryAfter - memoryBefore) / 1024.0:F1} KB");
        Console.WriteLine($"Memory/Date: {memoryUsedPerDate:F2} bytes");
        Console.WriteLine($"Projected for 10 patterns: {(memoryAfter - memoryBefore) * 10 / 1024.0 / 1024.0:F2} MB");
    }

    [Fact]
    public void Scalability_ComparePatternComplexity()
    {
        // Arrange
        var testCases = new Dictionary<string, string>
        {
            { "Simple Daily", "2 1 0" },
            { "Weekly (3 days)", "3 1 135" },
            { "Weekly (5 days)", "3 1 12345" },
            { "Bi-weekly", "3 2 135" },
            { "Every 3 days", "2 3 0" }
        };

        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2029, 12, 31);

        Console.WriteLine($"\n=== Scalability - Pattern Complexity Comparison (5 Years) ===");
        Console.WriteLine($"{"Pattern",-20} {"Occurrences",15} {"Time (ms)",12} {"Speed (dates/ms)",18}");
        Console.WriteLine(new string('-', 70));

        // Act & Assert
        foreach (var testCase in testCases)
        {
            var sw = Stopwatch.StartNew();
            var dates = ConflictDetectionService.RecurrenceMaterializer
                .Materialize(startDate, endDate, testCase.Value).ToList();
            sw.Stop();

            var speed = dates.Count / (double)sw.ElapsedMilliseconds;
            
            Console.WriteLine($"{testCase.Key,-20} {dates.Count,15:N0} {sw.ElapsedMilliseconds,12} {speed,18:F2}");
            
            sw.ElapsedMilliseconds.Should().BeLessThan(1000, $"{testCase.Key} should complete quickly");
        }
    }

    [Fact]
    public void Performance_WeekCalculations_LargeDataset()
    {
        // Arrange - Calculate week starts for 10,000 dates
        var dates = Enumerable.Range(0, 10000)
            .Select(i => new DateTime(2025, 1, 1).AddDays(i % 365))
            .ToList();
        
        var weekStartDay = DayOfWeek.Wednesday;
        var stopwatch = Stopwatch.StartNew();

        // Act
        var weekStarts = dates.Select(date =>
        {
            var daysFromWeekStart = ((int)date.DayOfWeek - (int)weekStartDay + 7) % 7;
            return date.AddDays(-daysFromWeekStart);
        }).ToList();

        stopwatch.Stop();

        // Assert
        weekStarts.Should().HaveCount(10000);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(100);

        Console.WriteLine($"\n=== Performance - Week Start Calculations ===");
        Console.WriteLine($"Dates Processed: 10,000");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Throughput: {10000 / (stopwatch.ElapsedMilliseconds / 1000.0):F0} calculations/sec");
    }

    [Theory]
    [InlineData(365, 100)]      // 1 year - should be under 100ms
    [InlineData(1826, 500)]     // 5 years - should be under 500ms
    [InlineData(3652, 1000)]    // 10 years - should be under 1 second
    public void Performance_VariousTimeRanges_MeetsThresholds(int days, int maxMilliseconds)
    {
        // Arrange
        var startDate = new DateTime(2025, 1, 1);
        var endDate = startDate.AddDays(days - 1);
        var recurrenceRule = "2 1 0"; // Daily

        // Act
        var stopwatch = Stopwatch.StartNew();
        var dates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();
        stopwatch.Stop();

        // Assert
        dates.Should().HaveCount(days);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(maxMilliseconds,
            $"{days} days should process in under {maxMilliseconds}ms");

        Console.WriteLine($"\n{days} days: {stopwatch.ElapsedMilliseconds}ms ({dates.Count / (stopwatch.ElapsedMilliseconds / 1000.0):F0} dates/sec)");
    }
}
