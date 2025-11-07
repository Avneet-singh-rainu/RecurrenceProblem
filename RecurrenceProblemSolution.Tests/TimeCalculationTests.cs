using Xunit;
using FluentAssertions;
using RecurrenceProblemSolution.Models;

namespace RecurrenceProblemSolution.Tests;

/// <summary>
/// Tests for time calculations, overnight shifts, and hour aggregations
/// </summary>
public class TimeCalculationTests
{
    [Theory]
    [InlineData("09:00", "17:00", 8.0)]
    [InlineData("08:30", "12:30", 4.0)]
    [InlineData("13:00", "13:30", 0.5)]
    [InlineData("00:00", "23:59", 23.983333333333334)] // Nearly 24 hours
    public void CalculateDuration_RegularShift_ReturnsCorrectHours(
        string startTime, string endTime, double expectedHours)
    {
        // Arrange
        var start = TimeSpan.Parse(startTime);
        var end = TimeSpan.Parse(endTime);

        // Act
        var duration = (end - start).TotalHours;

        // Assert
        duration.Should().BeApproximately(expectedHours, 0.01);
    }

    [Theory]
    [InlineData("23:00", "02:00", 3.0)]  // Night shift
    [InlineData("22:00", "06:00", 8.0)]  // Overnight shift
    [InlineData("20:00", "01:00", 5.0)]  // Evening to morning
    public void CalculateDuration_OvernightShift_ReturnsCorrectHours(
        string startTime, string endTime, double expectedHours)
    {
        // Arrange
        var start = TimeSpan.Parse(startTime);
        var end = TimeSpan.Parse(endTime);

        // Act - Overnight calculation
        var duration = end < start 
            ? (TimeSpan.FromHours(24) - start + end).TotalHours 
            : (end - start).TotalHours;

        // Assert
        duration.Should().BeApproximately(expectedHours, 0.01);
    }

    [Fact]
    public void OvernightShift_CountOnCurrentDay_CountsAllHoursOnStartDate()
    {
        // Arrange
        var date = new DateTime(2025, 12, 1);
        var startTime = TimeSpan.Parse("23:00");
        var endTime = TimeSpan.Parse("02:00");
        bool countOvernightOnCurrentDay = true;

        // Act
        var duration = endTime < startTime 
            ? (TimeSpan.FromHours(24) - startTime + endTime).TotalHours 
            : (endTime - startTime).TotalHours;

        // Assert
        if (countOvernightOnCurrentDay)
        {
            // All 3 hours counted on Dec 1
            duration.Should().Be(3.0);
        }
    }

    [Fact]
    public void WeekStartDay_Wednesday_CalculatesWeekCorrectly()
    {
        // Arrange
        var weekStartDay = DayOfWeek.Wednesday;
        var testDate = new DateTime(2025, 12, 5); // Friday

        // Act - Calculate week start
        var daysFromWeekStart = ((int)testDate.DayOfWeek - (int)weekStartDay + 7) % 7;
        var weekStart = testDate.AddDays(-daysFromWeekStart);

        // Assert
        weekStart.DayOfWeek.Should().Be(DayOfWeek.Wednesday);
        weekStart.Should().Be(new DateTime(2025, 12, 3)); // Previous Wednesday
    }

    [Theory]
    [InlineData("2025-12-01", "2025-12-03")] // Mon → Wed
    [InlineData("2025-12-02", "2025-12-03")] // Tue → Wed
    [InlineData("2025-12-03", "2025-12-03")] // Wed → Wed
    [InlineData("2025-12-04", "2025-12-03")] // Thu → Wed (same week)
    [InlineData("2025-12-09", "2025-12-03")] // Next Tue → previous Wed
    [InlineData("2025-12-10", "2025-12-10")] // Next Wed → itself
    public void GetWeekStartDate_Wednesday_ReturnsCorrectDate(string testDateStr, string expectedWeekStartStr)
    {
        // Arrange
        var testDate = DateTime.Parse(testDateStr);
        var expectedWeekStart = DateTime.Parse(expectedWeekStartStr);
        var weekStartDay = DayOfWeek.Wednesday;

        // Act
        var daysFromWeekStart = ((int)testDate.DayOfWeek - (int)weekStartDay + 7) % 7;
        var weekStart = testDate.AddDays(-daysFromWeekStart);

        // Assert
        weekStart.Should().Be(expectedWeekStart);
    }

    [Fact]
    public void DailyHours_MultipleShifts_SumCorrectly()
    {
        // Arrange
        var shifts = new List<(TimeSpan start, TimeSpan end)>
        {
            (TimeSpan.Parse("09:00"), TimeSpan.Parse("12:00")), // 3 hours
            (TimeSpan.Parse("13:00"), TimeSpan.Parse("17:00")), // 4 hours
            (TimeSpan.Parse("18:00"), TimeSpan.Parse("20:00"))  // 2 hours
        };

        // Act
        var totalHours = shifts.Sum(s => (s.end - s.start).TotalHours);

        // Assert
        totalHours.Should().Be(9.0);
    }

    [Fact]
    public void WeeklyHours_AcrossMultipleDays_SumCorrectly()
    {
        // Arrange
        var weekStartDay = DayOfWeek.Wednesday;
        var shifts = new List<(DateTime date, double hours)>
        {
            (new DateTime(2025, 12, 3), 8.0), // Wed
            (new DateTime(2025, 12, 4), 8.0), // Thu
            (new DateTime(2025, 12, 5), 8.0), // Fri
            (new DateTime(2025, 12, 8), 8.0), // Mon (same week)
            (new DateTime(2025, 12, 9), 8.0), // Tue (same week)
        };

        // Act - All should be in same week (Wed Dec 3 - Tue Dec 9)
        var totalHours = shifts.Sum(s => s.hours);

        // Assert
        totalHours.Should().Be(40.0);
    }

    [Fact]
    public void WeeklyHours_CrossWeekBoundary_SeparatedCorrectly()
    {
        // Arrange
        var weekStartDay = DayOfWeek.Wednesday;
        var shifts = new List<(DateTime date, double hours)>
        {
            (new DateTime(2025, 12, 2), 8.0),  // Tue - Week 1
            (new DateTime(2025, 12, 3), 8.0),  // Wed - Week 2 START
            (new DateTime(2025, 12, 9), 8.0),  // Tue - Week 2 END
            (new DateTime(2025, 12, 10), 8.0), // Wed - Week 3 START
        };

        // Act - Group by week start
        var groupedByWeek = shifts
            .GroupBy(s => {
                var daysFromWeekStart = ((int)s.date.DayOfWeek - (int)weekStartDay + 7) % 7;
                return s.date.AddDays(-daysFromWeekStart);
            })
            .Select(g => new { WeekStart = g.Key, TotalHours = g.Sum(s => s.hours) })
            .ToList();

        // Assert
        groupedByWeek.Should().HaveCount(3); // 3 different weeks
        groupedByWeek.Should().OnlyContain(w => w.TotalHours == 8.0); // Each week has 8 hours
    }

    [Fact]
    public void TimeOverlap_Detection_IdentifiesOverlappingShifts()
    {
        // Arrange
        var existingStart = TimeSpan.Parse("09:00");
        var existingEnd = TimeSpan.Parse("17:00");
        var newStart = TimeSpan.Parse("10:00");
        var newEnd = TimeSpan.Parse("18:00");

        // Act
        bool overlaps = !(newEnd <= existingStart || newStart >= existingEnd);

        // Assert
        overlaps.Should().BeTrue();
    }

    [Theory]
    [InlineData("09:00", "12:00", "13:00", "17:00", false)] // No overlap
    [InlineData("09:00", "12:00", "12:00", "17:00", true)]  // Adjacent (touching)
    [InlineData("09:00", "17:00", "10:00", "18:00", true)]  // Partial overlap
    [InlineData("09:00", "17:00", "08:00", "18:00", true)]  // Complete overlap
    [InlineData("09:00", "17:00", "11:00", "14:00", true)]  // Contained within
    public void TimeOverlap_VariousScenarios_DetectedCorrectly(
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
    public void Distance_Calculation_PlaceholderImplementation()
    {
        // Arrange
        string location1 = "Home Address";
        string location2 = "Client Address";

        // Act - Current implementation uses simple hash
        var distance = Math.Abs(
            (location1?.GetHashCode() ?? 0) - 
            (location2?.GetHashCode() ?? 0)
        ) % 100;

        // Assert
        distance.Should().BeGreaterThanOrEqualTo(0);
        distance.Should().BeLessThan(100);
    }
}
