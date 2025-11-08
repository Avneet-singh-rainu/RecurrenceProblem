using Xunit;
using FluentAssertions;
using RecurrenceProblemSolution.Services;
using RecurrenceProblemSolution.Models;
using Npgsql;
using System.Diagnostics;

namespace RecurrenceProblemSolution.Tests;

/// <summary>
/// Unit tests for ConflictDetectionService.MaterializeAndDetectConflicts
/// These tests work WITHOUT requiring database schema (empty tables are fine)
/// Tests that have existing patterns will be skipped if database is empty
/// </summary>
public class ConflictDetectionServiceUnitTests
{
    private readonly string _connString;

    public ConflictDetectionServiceUnitTests()
    {
        _connString = "Host=localhost;Username=postgres;Password=Ninjah2r@123;Database=Test";
    }

    [Fact]
    public void MaterializeAndDetectConflicts_NoExistingPatterns_GeneratesShifts()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var existingPatterns = new List<PatternData>(); // Empty - no database query needed

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "John Doe",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "John Doe",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            RecurrenceRule = "2 1 0", // Daily
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            existingPatterns,
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        shifts.Should().HaveCount(7, "daily schedule for 7 days");
        shifts.Should().OnlyContain(s => s.IsNewSchedule, "all shifts are from new schedule");
        shifts.Should().OnlyContain(s => s.DurationHours == 8.0, "8-hour shifts (9 AM - 5 PM)");
        shifts.Should().OnlyContain(s => s.CaregiverName == "John Doe");
        conflicts.Should().BeEmpty("no existing patterns means no conflicts");

        Console.WriteLine($"✓ Generated {shifts.Count} shifts, {conflicts.Count} conflicts");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_WeeklyRecurrence_GeneratesCorrectDays()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Jane Smith",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60
        };

        // Monday, Wednesday, Friday only
        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 101,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Jane Smith",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1), // Monday
            EndDate = new DateTime(2025, 12, 7), // Sunday
            StartTime = new TimeSpan(10, 0, 0),
            EndTime = new TimeSpan(14, 0, 0),
            RecurrenceRule = "3 1 135", // Weekly on Mon/Wed/Fri
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            new List<PatternData>(),
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        shifts.Should().HaveCount(3, "Mon, Wed, Fri = 3 days");
        shifts.Select(s => s.Date.DayOfWeek).Should().OnlyContain(d => 
            d == DayOfWeek.Monday || d == DayOfWeek.Wednesday || d == DayOfWeek.Friday);
        
        Console.WriteLine($"✓ Weekly pattern: {string.Join(", ", shifts.Select(s => $"{s.Date:ddd MM/dd}"))}");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_CaregiverUnavailable_AllDay_DetectsConflict()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Bob Johnson",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60,
            UnavailablePeriods = new List<UnavailabilityPeriod>
            {
                new UnavailabilityPeriod
                {
                    StartDate = new DateTime(2025, 12, 3),
                    EndDate = new DateTime(2025, 12, 5),
                    Reason = "Personal vacation"
                    // No StartTime/EndTime = all day unavailable
                }
            }
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 102,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Bob Johnson",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            RecurrenceRule = "2 1 0",
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            new List<PatternData>(),
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        var unavailableConflicts = conflicts.Where(c => c.Type == ConflictType.CaregiverNotAvailable).ToList();
        unavailableConflicts.Should().HaveCount(3, "Dec 3, 4, 5 = 3 days");
        unavailableConflicts.Should().OnlyContain(c => c.Description.Contains("Personal vacation"));
        unavailableConflicts.Should().OnlyContain(c => c.Description.Contains("all day"));

        Console.WriteLine($"✓ Unavailability conflicts: {unavailableConflicts.Count}");
        foreach (var c in unavailableConflicts)
        {
            Console.WriteLine($"  - {c.AffectedDate:MM/dd}: {c.Description}");
        }
    }

    [Fact]
    public void MaterializeAndDetectConflicts_CaregiverUnavailable_SpecificTime_DetectsConflict()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Alice Brown",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60,
            UnavailablePeriods = new List<UnavailabilityPeriod>
            {
                new UnavailabilityPeriod
                {
                    StartDate = new DateTime(2025, 12, 3),
                    EndDate = new DateTime(2025, 12, 3),
                    StartTime = new TimeSpan(14, 0, 0), // 2 PM
                    EndTime = new TimeSpan(18, 0, 0), // 6 PM
                    Reason = "Doctor appointment"
                }
            }
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 103,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Alice Brown",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0), // Overlaps 2-6 PM unavailability
            RecurrenceRule = "2 1 0",
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            new List<PatternData>(),
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        var unavailableConflicts = conflicts.Where(c => c.Type == ConflictType.CaregiverNotAvailable).ToList();
        unavailableConflicts.Should().HaveCount(1, "only Dec 3 has conflict");
        unavailableConflicts.First().Description.Should().Contain("14:00-18:00");
        unavailableConflicts.First().Description.Should().Contain("Doctor appointment");

        Console.WriteLine($"✓ Time-specific unavailability: {unavailableConflicts.First().Description}");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_ExpiredLicense_DetectsComplianceConflict()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Charlie Davis",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60,
            LicenseExpiry = new DateTime(2025, 12, 3) // Expires on Dec 3
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 104,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Charlie Davis",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            RecurrenceRule = "2 1 0",
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            new List<PatternData>(),
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        var complianceConflicts = conflicts.Where(c => c.Type == ConflictType.CaregiverComplianceExpired).ToList();
        complianceConflicts.Should().HaveCountGreaterThanOrEqualTo(4, "Dec 3-7 = at least 4 days");
        complianceConflicts.Should().OnlyContain(c => c.Description.Contains("License expired"));
        complianceConflicts.Should().OnlyContain(c => c.AffectedDate >= new DateTime(2025, 12, 3));

        Console.WriteLine($"✓ Compliance conflicts: {complianceConflicts.Count} days");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_ExpiredInsurance_ChoosesEarliestExpiry()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Diana Evans",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60,
            LicenseExpiry = new DateTime(2025, 12, 10), // Later
            InsuranceExpiry = new DateTime(2025, 12, 3), // Earlier - should be reported
            CertificationExpiry = new DateTime(2025, 12, 15) // Even later
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 105,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Diana Evans",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            RecurrenceRule = "2 1 0",
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            new List<PatternData>(),
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        var complianceConflicts = conflicts.Where(c => c.Type == ConflictType.CaregiverComplianceExpired).ToList();
        complianceConflicts.Should().NotBeEmpty();
        complianceConflicts.Should().OnlyContain(c => c.Description.Contains("Insurance"));

        Console.WriteLine($"✓ Earliest expiry detected: Insurance (not License or Certification)");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_NotPreferredClient_DetectsAllOccurrences()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Edward Foster",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60,
            NotPreferredClients = new List<string> { "Difficult Client", "Another Client" }
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 106,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Edward Foster",
            ClientName = "Difficult Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            RecurrenceRule = "2 1 0",
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            new List<PatternData>(),
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        var preferenceConflicts = conflicts.Where(c => c.Type == ConflictType.CaregiverNotPreferred).ToList();
        preferenceConflicts.Should().HaveCount(7, "all 7 days");
        preferenceConflicts.Should().OnlyContain(c => c.Description.Contains("Difficult Client"));
        preferenceConflicts.Should().OnlyContain(c => c.ClientName == "Difficult Client");

        Console.WriteLine($"✓ Preference conflicts: {preferenceConflicts.Count} (all occurrences)");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_OvernightShift_CalculatesDurationCorrectly()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Fiona Green",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60
        };

        // Overnight shift: 11 PM to 7 AM (8 hours)
        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 107,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Fiona Green",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(23, 0, 0), // 11 PM
            EndTime = new TimeSpan(7, 0, 0), // 7 AM next day
            RecurrenceRule = "2 1 0",
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            new List<PatternData>(),
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        shifts.Should().HaveCount(7);
        shifts.Should().OnlyContain(s => s.DurationHours == 8.0, "overnight 11PM-7AM = 8 hours");
        shifts.Should().OnlyContain(s => s.StartTime == new TimeSpan(23, 0, 0));
        shifts.Should().OnlyContain(s => s.EndTime == new TimeSpan(7, 0, 0));
        conflicts.Should().BeEmpty("no hour limits exceeded");

        Console.WriteLine($"✓ Overnight shift duration: {shifts.First().DurationHours} hours");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_PatternIdNotZero_SkipsAllConflictChecks()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "George Harris",
            MaxDailyHours = 8, // Very low limit
            MaxWeeklyHours = 40,
            LicenseExpiry = new DateTime(2025, 11, 30), // Already expired
            NotPreferredClients = new List<string> { "Test Client" },
            UnavailablePeriods = new List<UnavailabilityPeriod>
            {
                new UnavailabilityPeriod
                {
                    StartDate = new DateTime(2025, 12, 1),
                    EndDate = new DateTime(2025, 12, 7),
                    Reason = "Vacation"
                }
            }
        };

        // PatternId = 5 (not zero) means updating existing pattern, skip conflict detection
        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 108,
            PatternId = 5, // NOT zero!
            CaregiverId = 1,
            CaregiverName = "George Harris",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(19, 0, 0), // 10 hours - exceeds daily limit
            RecurrenceRule = "2 1 0",
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            new List<PatternData>(),
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        shifts.Should().HaveCount(7);
        conflicts.Should().BeEmpty("PatternId != 0 means skip ALL conflict detection");

        Console.WriteLine($"✓ PatternId={newSchedule.PatternId} → {conflicts.Count} conflicts (all skipped)");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_Performance_MultipleMonths()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Helen Irving",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60
        };

        // 6 months of daily shifts
        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 109,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Helen Irving",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2026, 5, 31),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            RecurrenceRule = "2 1 0", // Daily
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var stopwatch = Stopwatch.StartNew();
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            new List<PatternData>(),
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );
        stopwatch.Stop();

        // Assert
        shifts.Should().HaveCountGreaterThan(150, "6 months ≈ 180 days");
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(1000, "should complete within 1 second");

        Console.WriteLine($"\n=== Performance Test ===");
        Console.WriteLine($"Shifts: {shifts.Count:N0}");
        Console.WriteLine($"Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Throughput: {(shifts.Count / (stopwatch.Elapsed.TotalSeconds > 0 ? stopwatch.Elapsed.TotalSeconds : 0.001)):N0} shifts/sec");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_CumulativeHours_CalculatedCorrectly()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Ivan Jones",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 110,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Ivan Jones",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1), // Monday
            EndDate = new DateTime(2025, 12, 7), // Sunday
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0), // 8 hours/day
            RecurrenceRule = "2 1 0",
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            new List<PatternData>(),
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert - Check cumulative hours are populated
        shifts.Should().OnlyContain(s => s.CumulativeDailyHours == 8.0, "only one 8-hour shift per day");
        
        // Group by week and check weekly totals
        var weekGroups = shifts.GroupBy(s => s.WeekStartDate);
        foreach (var week in weekGroups)
        {
            var weeklyHours = week.First().CumulativeWeeklyHours;
            var expectedHours = week.Count() * 8.0;
            weeklyHours.Should().Be(expectedHours, $"week starting {week.Key:MM/dd}");
        }

        Console.WriteLine($"✓ Cumulative hours validated:");
        Console.WriteLine($"  Daily: {shifts.First().CumulativeDailyHours} hrs/day");
        Console.WriteLine($"  Weekly: {shifts.First().CumulativeWeeklyHours} hrs/week");
    }
}
