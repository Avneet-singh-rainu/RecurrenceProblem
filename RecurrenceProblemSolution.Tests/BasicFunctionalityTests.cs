using Xunit;
using FluentAssertions;
using RecurrenceProblemSolution.Services;

namespace RecurrenceProblemSolution.Tests;

/// <summary>
/// Simple integration tests that verify basic functionality
/// These tests verify the core recurrence and date logic without requiring database
/// </summary>
public class BasicFunctionalityTests
{
    [Fact]
    public void MaterializeDaily_DecemberWeek_GeneratesSevenDays()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1);
        var endDate = new DateTime(2025, 12, 7);
        var recurrenceRule = "2 1 0"; // Daily

        // Act
        var dates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        dates.Should().HaveCount(7);
        dates.First().Should().Be(new DateTime(2025, 12, 1));
        dates.Last().Should().Be(new DateTime(2025, 12, 7));
    }

    [Fact]
    public void MaterializeWeekly_MondayWednesdayFriday_GeneratesCorrectDates()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1); // Monday
        var endDate = new DateTime(2025, 12, 31);
        var recurrenceRule = "3 1 135"; // Weekly Mon/Wed/Fri

        // Act
        var dates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        dates.Should().OnlyContain(d => 
            d.DayOfWeek == DayOfWeek.Monday || 
            d.DayOfWeek == DayOfWeek.Wednesday || 
            d.DayOfWeek == DayOfWeek.Friday);
        dates.Should().HaveCount(14);
    }

    [Fact]
    public void OvernightShift_Calculation_WorksCorrectly()
    {
        // Arrange
        var startTime = TimeSpan.Parse("23:00");
        var endTime = TimeSpan.Parse("02:00"); // Next day

        // Act - Calculate overnight duration
        var duration = endTime < startTime 
            ? (TimeSpan.FromHours(24) - startTime + endTime).TotalHours 
            : (endTime - startTime).TotalHours;

        // Assert
        duration.Should().Be(3.0); // 3 hours total
    }

    [Theory]
    [InlineData("2025-12-01", "2025-12-03")] // Mon → Wed
    [InlineData("2025-12-03", "2025-12-03")] // Wed → Wed
    [InlineData("2025-12-05", "2025-12-03")] // Fri → Wed
    public void WeekStart_Wednesday_CalculatesCorrectly(string testDateStr, string expectedWeekStartStr)
    {
        // Arrange
        var testDate = DateTime.Parse(testDateStr);
        var expectedWeekStart = DateTime.Parse(expectedWeekStartStr);
        var weekStartDay = DayOfWeek.Wednesday;

        // Act
        var daysFromWeekStart = ((int)testDate.DayOfWeek - (int)weekStartDay + 7) % 7;
        var calculatedWeekStart = testDate.AddDays(-daysFromWeekStart);

        // Assert
        calculatedWeekStart.Should().Be(expectedWeekStart);
        calculatedWeekStart.DayOfWeek.Should().Be(DayOfWeek.Wednesday);
    }

    [Theory]
    [InlineData("09:00", "17:00", "10:00", "18:00", true)]  // Overlap
    [InlineData("09:00", "12:00", "13:00", "17:00", false)] // No overlap
    [InlineData("09:00", "12:00", "12:00", "17:00", true)]  // Adjacent (touching)
    [InlineData("09:00", "17:00", "11:00", "14:00", true)]  // Contained
    public void TimeOverlap_Detection_WorksCorrectly(
        string exist1, string exist2, string new1, string new2, bool shouldOverlap)
    {
        // Arrange
        var existingStart = TimeSpan.Parse(exist1);
        var existingEnd = TimeSpan.Parse(exist2);
        var newStart = TimeSpan.Parse(new1);
        var newEnd = TimeSpan.Parse(new2);

        // Act
        bool overlaps = !(newEnd <= existingStart || newStart >= existingEnd);

        // Assert
        overlaps.Should().Be(shouldOverlap);
    }

    [Fact]
    public void DailyHours_MultipleShifts_AggregateCorrectly()
    {
        // Arrange
        var shifts = new List<(TimeSpan start, TimeSpan end)>
        {
            (TimeSpan.Parse("09:00"), TimeSpan.Parse("12:00")), // 3 hours
            (TimeSpan.Parse("14:00"), TimeSpan.Parse("18:00")), // 4 hours
        };

        // Act
        var totalHours = shifts.Sum(s => (s.end - s.start).TotalHours);

        // Assert
        totalHours.Should().Be(7.0);
    }

    [Fact]
    public void RecurrenceRule_QuotedAndUnquoted_BehaveTheSame()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 1);
        var endDate = new DateTime(2025, 12, 7);
        var quotedRule = "\"2 1 0\"";
        var unquotedRule = "2 1 0";

        // Act
        var quotedDates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, quotedRule).ToList();
        var unquotedDates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, unquotedRule).ToList();

        // Assert
        quotedDates.Should().BeEquivalentTo(unquotedDates);
    }

    [Fact]
    public void SingleOccurrence_GeneratesOnlyOneDate()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 15);
        var endDate = new DateTime(2025, 12, 15);
        var recurrenceRule = "1 1 0";

        // Act
        var dates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();

        // Assert
        dates.Should().ContainSingle();
        dates[0].Should().Be(new DateTime(2025, 12, 15));
    }

    [Fact]
    public void LargeRecurrence_OneYear_CompletesQuickly()
    {
        // Arrange
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2025, 12, 31);
        var recurrenceRule = "2 1 0"; // Daily for entire year
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        // Act
        var dates = ConflictDetectionService.RecurrenceMaterializer
            .Materialize(startDate, endDate, recurrenceRule).ToList();
        stopwatch.Stop();

        // Assert
        dates.Should().HaveCount(365); // 2025 is not a leap year
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(1000, "materialization should be fast");
    }
}
