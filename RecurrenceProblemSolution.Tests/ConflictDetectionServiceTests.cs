using Xunit;
using FluentAssertions;
using RecurrenceProblemSolution.Services;
using RecurrenceProblemSolution.Models;
using Npgsql;
using System.Diagnostics;

namespace RecurrenceProblemSolution.Tests;

/// <summary>
/// Integration tests for ConflictDetectionService.MaterializeAndDetectConflicts
/// These tests require a database connection but create test data in-memory
/// </summary>
public class ConflictDetectionServiceTests
{
    private readonly string _connString;

    public ConflictDetectionServiceTests()
    {
        _connString = "Host=localhost;Username=postgres;Password=Ninjah2r@123;Database=Test";
    }

    [Fact]
    public void MaterializeAndDetectConflicts_NoExistingPatterns_NoConflicts()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var existingPatterns = new List<PatternData>(); // No existing patterns

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0, // 0 means detect conflicts
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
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
        shifts.Should().HaveCount(7, "should have 7 daily shifts");
        shifts.Should().OnlyContain(s => s.IsNewSchedule, "all shifts should be new");
        conflicts.Should().BeEmpty("no existing patterns means no conflicts");

        Console.WriteLine($"✓ Generated {shifts.Count} shifts with {conflicts.Count} conflicts");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_TimeOverlap_DetectsConflict()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        // Existing pattern: 9 AM - 5 PM daily
        var existingPatterns = new List<PatternData>
        {
            new PatternData
            {
                ScheduleId = 1,
                PatternId = 1,
                CaregiverId = 1,
                CaregiverName = "Test Caregiver",
                StartDate = new DateTime(2025, 12, 1),
                EndDate = new DateTime(2025, 12, 31),
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(17, 0, 0),
                RecurrenceRule = "2 1 0", // Daily
                ClientLocation = "28.7041,77.1025"
            }
        };

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60
        };

        // New schedule: 12 PM - 8 PM (overlaps with existing 9-5)
        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            ClientName = "New Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(12, 0, 0),
            EndTime = new TimeSpan(20, 0, 0),
            RecurrenceRule = "2 1 0",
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
        shifts.Should().HaveCountGreaterThan(7, "should have existing + new shifts");
        conflicts.Should().NotBeEmpty("should detect time overlap");
        conflicts.Should().Contain(c => c.Type == ConflictType.ScheduleOverlap);
        conflicts.Where(c => c.Type == ConflictType.ScheduleOverlap).Should().HaveCount(7, "overlap on all 7 days");

        Console.WriteLine($"✓ Detected {conflicts.Count} conflicts:");
        foreach (var conflict in conflicts)
        {
            Console.WriteLine($"  - {conflict.Type}: {conflict.Description}");
        }
    }

    [Fact]
    public void MaterializeAndDetectConflicts_DailyHourLimit_DetectsConflict()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        // Existing pattern: 8-hour shift
        var existingPatterns = new List<PatternData>
        {
            new PatternData
            {
                ScheduleId = 1,
                PatternId = 1,
                CaregiverId = 1,
                CaregiverName = "Test Caregiver",
                StartDate = new DateTime(2025, 12, 1),
                EndDate = new DateTime(2025, 12, 7),
                StartTime = new TimeSpan(6, 0, 0),
                EndTime = new TimeSpan(14, 0, 0), // 8 hours
                RecurrenceRule = "2 1 0",
                ClientLocation = "28.7041,77.1025"
            }
        };

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 12, // Only 12 hours allowed per day
            MaxWeeklyHours = 60
        };

        // New schedule: 6-hour shift (total would be 14 hours, exceeding limit)
        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(14, 0, 0),
            EndTime = new TimeSpan(20, 0, 0), // 6 hours
            RecurrenceRule = "2 1 0",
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
        conflicts.Should().Contain(c => c.Type == ConflictType.ExceedsDailyHourLimit);
        conflicts.Where(c => c.Type == ConflictType.ExceedsDailyHourLimit).Should().HaveCount(7, "exceeds limit all 7 days");

        Console.WriteLine($"✓ Daily hour limit conflicts detected: {conflicts.Count(c => c.Type == ConflictType.ExceedsDailyHourLimit)}");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_WeeklyHourLimit_DetectsConflict()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        // Existing pattern: 8 hours/day × 5 days = 40 hours/week
        var existingPatterns = new List<PatternData>
        {
            new PatternData
            {
                ScheduleId = 1,
                PatternId = 1,
                CaregiverId = 1,
                CaregiverName = "Test Caregiver",
                StartDate = new DateTime(2025, 12, 1),
                EndDate = new DateTime(2025, 12, 31),
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(17, 0, 0), // 8 hours
                RecurrenceRule = "3 1 12345", // Weekdays only
                ClientLocation = "28.7041,77.1025"
            }
        };

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 16,
            MaxWeeklyHours = 45 // Only 45 hours per week allowed
        };

        // New schedule: 8 hours/day on weekends (would push total over 45)
        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 31),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            RecurrenceRule = "3 1 67", // Weekends only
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
        conflicts.Should().Contain(c => c.Type == ConflictType.ExceedsWeeklyHourLimit);

        Console.WriteLine($"✓ Weekly hour limit conflicts: {conflicts.Count(c => c.Type == ConflictType.ExceedsWeeklyHourLimit)}");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_CaregiverUnavailable_DetectsConflict()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var existingPatterns = new List<PatternData>();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60,
            UnavailablePeriods = new List<UnavailabilityPeriod>
            {
                new UnavailabilityPeriod
                {
                    StartDate = new DateTime(2025, 12, 3),
                    EndDate = new DateTime(2025, 12, 5),
                    Reason = "Vacation"
                }
            }
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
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
            existingPatterns,
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        conflicts.Should().Contain(c => c.Type == ConflictType.CaregiverNotAvailable);
        conflicts.Where(c => c.Type == ConflictType.CaregiverNotAvailable).Should().HaveCount(3, "unavailable Dec 3-5");
        conflicts.Where(c => c.Type == ConflictType.CaregiverNotAvailable)
            .Should().OnlyContain(c => c.Description.Contains("Vacation"));

        Console.WriteLine($"✓ Unavailability conflicts: {conflicts.Count(c => c.Type == ConflictType.CaregiverNotAvailable)}");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_ExpiredLicense_DetectsConflict()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var existingPatterns = new List<PatternData>();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60,
            LicenseExpiry = new DateTime(2025, 12, 3) // License expires on Dec 3
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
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
            existingPatterns,
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        conflicts.Should().Contain(c => c.Type == ConflictType.CaregiverComplianceExpired);
        conflicts.Where(c => c.Type == ConflictType.CaregiverComplianceExpired)
            .Should().HaveCountGreaterThanOrEqualTo(4, "expired from Dec 3 onwards");

        Console.WriteLine($"✓ Compliance conflicts: {conflicts.Count(c => c.Type == ConflictType.CaregiverComplianceExpired)}");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_NotPreferredClient_DetectsConflict()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var existingPatterns = new List<PatternData>();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60,
            NotPreferredClients = new List<string> { "Difficult Client" }
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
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
            existingPatterns,
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );

        // Assert
        conflicts.Should().Contain(c => c.Type == ConflictType.CaregiverNotPreferred);
        conflicts.Where(c => c.Type == ConflictType.CaregiverNotPreferred).Should().HaveCount(7, "all 7 days");

        Console.WriteLine($"✓ Preference conflicts: {conflicts.Count(c => c.Type == ConflictType.CaregiverNotPreferred)}");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_OvernightShift_CalculatesHoursCorrectly()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        var existingPatterns = new List<PatternData>();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60
        };

        // Overnight shift: 11 PM - 3 AM (4 hours)
        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(23, 0, 0),
            EndTime = new TimeSpan(3, 0, 0), // Next day
            RecurrenceRule = "2 1 0",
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
        shifts.Should().OnlyContain(s => s.DurationHours == 4.0, "overnight shift is 4 hours");
        conflicts.Should().BeEmpty("no conflicts expected");

        Console.WriteLine($"✓ Overnight shifts calculated correctly: {shifts.First().DurationHours} hours");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_PatternIdNotZero_SkipsConflictDetection()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        // Existing pattern with time overlap
        var existingPatterns = new List<PatternData>
        {
            new PatternData
            {
                ScheduleId = 1,
                PatternId = 1,
                CaregiverId = 1,
                CaregiverName = "Test Caregiver",
                StartDate = new DateTime(2025, 12, 1),
                EndDate = new DateTime(2025, 12, 7),
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(17, 0, 0),
                RecurrenceRule = "2 1 0",
                ClientLocation = "28.7041,77.1025"
            }
        };

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60
        };

        // New schedule with PatternId != 0 (updating existing pattern)
        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 5, // NOT zero - should skip conflict detection
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(12, 0, 0),
            EndTime = new TimeSpan(20, 0, 0),
            RecurrenceRule = "2 1 0",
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
        conflicts.Should().BeEmpty("PatternId != 0 means skip conflict detection");

        Console.WriteLine($"✓ PatternId={newSchedule.PatternId} skipped conflict detection");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_Performance_LargeDataset()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        // Create 10 existing patterns
        var existingPatterns = Enumerable.Range(1, 10).Select(i => new PatternData
        {
            ScheduleId = i,
            PatternId = i,
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            StartDate = new DateTime(2025, 1, 1),
            EndDate = new DateTime(2025, 12, 31),
            StartTime = new TimeSpan(8 + i % 3, 0, 0),
            EndTime = new TimeSpan(16 + i % 3, 0, 0),
            RecurrenceRule = "3 1 135", // Mon/Wed/Fri
            ClientLocation = "28.7041,77.1025"
        }).ToList();

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 16,
            MaxWeeklyHours = 60
        };

        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            ClientName = "Test Client",
            StartDate = new DateTime(2025, 1, 1),
            EndDate = new DateTime(2025, 12, 31),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            RecurrenceRule = "2 1 0", // Daily
            ClientLocation = "28.7041,77.1025"
        };

        // Act
        var stopwatch = Stopwatch.StartNew();
        var (shifts, conflicts) = ConflictDetectionService.MaterializeAndDetectConflicts(
            conn,
            existingPatterns,
            newSchedule.StartDate,
            newSchedule.EndDate,
            caregiverData,
            newSchedule
        );
        stopwatch.Stop();

        // Assert
        shifts.Should().HaveCountGreaterThan(1000, "large dataset");
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(5000, "should complete within 5 seconds");

        Console.WriteLine($"\n=== Performance Test Results ===");
        Console.WriteLine($"Total Shifts: {shifts.Count:N0}");
        Console.WriteLine($"Conflicts: {conflicts.Count:N0}");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Throughput: {shifts.Count / (stopwatch.Elapsed.TotalSeconds > 0 ? stopwatch.Elapsed.TotalSeconds : 0.001):N0} shifts/sec");
    }

    [Fact]
    public void MaterializeAndDetectConflicts_MultipleConflictTypes_DetectsAll()
    {
        // Arrange
        using var conn = new NpgsqlConnection(_connString);
        conn.Open();

        // Existing pattern with time overlap
        var existingPatterns = new List<PatternData>
        {
            new PatternData
            {
                ScheduleId = 1,
                PatternId = 1,
                CaregiverId = 1,
                CaregiverName = "Test Caregiver",
                StartDate = new DateTime(2025, 12, 1),
                EndDate = new DateTime(2025, 12, 7),
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(13, 0, 0), // 4 hours
                RecurrenceRule = "2 1 0",
                ClientLocation = "28.7041,77.1025"
            }
        };

        var caregiverData = new CaregiverData
        {
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            MaxDailyHours = 10, // Will be exceeded
            MaxWeeklyHours = 60,
            LicenseExpiry = new DateTime(2025, 12, 5), // Expires mid-week
            NotPreferredClients = new List<string> { "Problem Client" }
        };

        // New schedule that will trigger multiple conflicts
        var newSchedule = new NewScheduleRequest
        {
            ScheduleId = 100,
            PatternId = 0,
            CaregiverId = 1,
            CaregiverName = "Test Caregiver",
            ClientName = "Problem Client", // Not preferred
            StartDate = new DateTime(2025, 12, 1),
            EndDate = new DateTime(2025, 12, 7),
            StartTime = new TimeSpan(11, 0, 0), // Overlaps existing 9-13
            EndTime = new TimeSpan(19, 0, 0), // 8 hours, total = 12 (exceeds daily limit)
            RecurrenceRule = "2 1 0",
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

        // Assert - Should detect multiple conflict types
        var conflictTypes = conflicts.Select(c => c.Type).Distinct().ToList();
        
        conflictTypes.Should().Contain(ConflictType.ScheduleOverlap, "time overlap exists");
        conflictTypes.Should().Contain(ConflictType.ExceedsDailyHourLimit, "exceeds 10-hour limit");
        conflictTypes.Should().Contain(ConflictType.CaregiverNotPreferred, "client not preferred");
        conflictTypes.Should().Contain(ConflictType.CaregiverComplianceExpired, "license expires");

        Console.WriteLine($"\n=== Multiple Conflict Types Detected ===");
        foreach (var type in conflictTypes)
        {
            var count = conflicts.Count(c => c.Type == type);
            Console.WriteLine($"{type}: {count} occurrences");
        }
        Console.WriteLine($"Total: {conflicts.Count} conflicts across {conflictTypes.Count} types");
    }
}
