using Xunit;
using FluentAssertions;
using RecurrenceProblemSolution.Services;

namespace RecurrenceProblemSolution.Tests;

/// <summary>
/// Tests for recurrence pattern materialization
/// Covers: Daily, Weekly patterns with various intervals and day configurations
/// </summary>
public class RecurrenceMaterializerTests
{
    [Fact]
    public void Materialize_DailyRecurrence_GeneratesCorrectDates()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1);
        var endDate = new DateTime(2025, 12, 7);
        var recurrenceRule = "2 1 0"; // Daily, every 1 day

        // Act
        var result = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        result.Should().HaveCount(7);
        result[0].Should().Be(new DateTime(2025, 12, 1));
        result[6].Should().Be(new DateTime(2025, 12, 7));
        
        // Should be consecutive days
        for (int i = 1; i < result.Count; i++)
        {
            result[i].Should().Be(result[i - 1].AddDays(1));
        }
    }

    [Fact]
    public void Materialize_WeeklyRecurrence_GeneratesOnlySpecifiedDays()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1); // Monday
        var endDate = new DateTime(2025, 12, 31);
        var recurrenceRule = "3 1 135"; // Weekly, every 1 week, Mon/Wed/Fri

        // Act
        var result = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        result.Should().OnlyContain(date => 
            date.DayOfWeek == DayOfWeek.Monday || 
            date.DayOfWeek == DayOfWeek.Wednesday || 
            date.DayOfWeek == DayOfWeek.Friday);
        
        // December 2025: Mon(1,8,15,22,29) + Wed(3,10,17,24,31) + Fri(5,12,19,26) = 14 days
        result.Should().HaveCount(14);
    }

    [Fact]
    public void Materialize_SingleOccurrence_GeneratesOneDate()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 15);
        var endDate = new DateTime(2025, 12, 15);
        var recurrenceRule = "1 1 0"; // Single occurrence

        // Act
        var result = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        result.Should().ContainSingle();
        result[0].Should().Be(new DateTime(2025, 12, 15));
    }

    [Theory]
    [InlineData("2 2 0", 4)] // Every 2 days: Dec 1, 3, 5, 7
    [InlineData("2 3 0", 3)] // Every 3 days: Dec 1, 4, 7
    [InlineData("2 1 0", 7)] // Every day: all 7 days
    public void Materialize_DailyWithInterval_GeneratesCorrectCount(string recurrenceRule, int expectedCount)
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1);
        var endDate = new DateTime(2025, 12, 7);

        // Act
        var result = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        result.Should().HaveCount(expectedCount);
    }

    [Fact]
    public void Materialize_WeeklyMonday_GeneratesOnlyMondays()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1); // Monday
        var endDate = new DateTime(2025, 12, 31);
        var recurrenceRule = "3 1 1"; // Weekly, every 1 week, Monday only

        // Act
        var result = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        result.Should().OnlyContain(date => date.DayOfWeek == DayOfWeek.Monday);
        result.Should().HaveCount(5); // 5 Mondays in Dec 2025
    }

    [Fact]
    public void Materialize_WeeklyTuesdayThursday_GeneratesCorrectDays()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1);
        var endDate = new DateTime(2025, 12, 31);
        var recurrenceRule = "3 1 24"; // Weekly, Tue/Thu

        // Act
        var result = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        result.Should().OnlyContain(date => 
            date.DayOfWeek == DayOfWeek.Tuesday || 
            date.DayOfWeek == DayOfWeek.Thursday);
        
        // December 2025: Tue(2,9,16,23,30) + Thu(4,11,18,25) = 9 days
        result.Should().HaveCount(9);
    }

    [Fact]
    public void Materialize_EmptyRule_ReturnsEmpty()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1);
        var endDate = new DateTime(2025, 12, 7);
        var recurrenceRule = "";

        // Act
        var result = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void Materialize_InvalidDateRange_ReturnsEmpty()
    {
        // Arrange - end before start
        var startDate = new DateTime(2025, 12, 7);
        var endDate = new DateTime(2025, 12, 1);
        var recurrenceRule = "2 1 0";

        // Act
        var result = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void Materialize_QuotedRule_WorksSameAsUnquoted()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1);
        var endDate = new DateTime(2025, 12, 7);
        var quotedRule = "\"2 1 0\"";
        var unquotedRule = "2 1 0";

        // Act
        var resultQuoted = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, quotedRule).ToList();
        var resultUnquoted = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, unquotedRule).ToList();

        // Assert
        resultQuoted.Should().BeEquivalentTo(resultUnquoted);
    }

    [Theory]
    [InlineData("3 1 1234567")] // All 7 days of week (should behave like daily)
    [InlineData("3 1 7654321")] // Days in reverse order (should still work)
    public void Materialize_WeeklyAllDays_GeneratesAllDays(string recurrenceRule)
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1);
        var endDate = new DateTime(2025, 12, 7);

        // Act
        var result = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        result.Should().HaveCount(7);
    }

    [Fact]
    public void Materialize_LongRange_OneYear_PerformsEfficiently()
    {
        // Arrange
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2025, 12, 31);
        var recurrenceRule = "2 1 0"; // Daily for entire year

        // Act
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();
        sw.Stop();

        // Assert
        result.Should().HaveCount(365); // 2025 is not a leap year
        sw.ElapsedMilliseconds.Should().BeLessThan(1000); // Should be fast
    }
}
