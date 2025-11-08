using Microsoft.EntityFrameworkCore;
using Scheduling.API.Data;
using Scheduling.API.DTOs.Requests;
using Scheduling.API.Services.Implementations;
using Xunit;

namespace Scheduling.API.IntegrationTests;

/// <summary>
/// Integration tests for the complete Schedule Insert Flow.
/// Tests ScheduleService.CreateScheduleAsync with real database operations.
/// </summary>
[Collection("Database collection")]
public class ScheduleInsertFlowTests
{
    private readonly TestDatabaseFixture _fixture;
    private readonly ApplicationDbContext _context;
    private readonly ScheduleService _scheduleService;
    private readonly ConflictDetectionService _conflictService;

    public ScheduleInsertFlowTests(TestDatabaseFixture fixture)
    {
        _fixture = fixture;
        _context = _fixture.CreateContext();
        _conflictService = new ConflictDetectionService(_context);
        _scheduleService = new ScheduleService(_context, _conflictService);
    }

    #region Test 1: Successful Schedule Creation

    [Fact]
    public async Task CreateSchedule_ValidRequest_CreatesSuccessfully()
    {
        // Arrange
        var request = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(30),
            RecurrenceRule = "3 1 23456", // Weekly: Mon-Fri
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(30),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(17, 0),
                    ServiceType = "Personal Care",
                    RecurrenceRule = "3 1 23456", // Weekly: Mon-Fri
                    HourlyRate = 35.00m,
                    Notes = "Regular weekday schedule"
                }
            },
            IgnoreConflicts = false
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Schedule);
        Assert.Equal(1, result.Schedule!.ClientId);
        Assert.Single(result.Schedule.Patterns);
        Assert.Equal("Alice Williams", result.Schedule.Patterns[0].CaregiverName);
        
        // Verify database persistence
        var dbSchedule = await _context.Schedules.FindAsync(result.Schedule.ScheduleId);
        Assert.NotNull(dbSchedule);
        Assert.True(dbSchedule!.IsActive);
        Assert.Equal("3 1 23456", dbSchedule.RecurrenceRule);
    }

    [Fact]
    //[fact skip:"--- Always one pattern at a time ---"]
    public async Task CreateSchedule_MultiplePatterns_CreatesAllPatterns()
    {
        // Arrange - Create schedule with 2 patterns (morning and afternoon)
        var request = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(30),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(30),
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(12, 0),
                    ServiceType = "Morning Care",
                    RecurrenceRule = "3 1 23456"
                },
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 3,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(30),
                    StartTime = new TimeOnly(13, 0),
                    EndTime = new TimeOnly(17, 0),
                    ServiceType = "Afternoon Care",
                    RecurrenceRule = "3 1 23456"
                }
            }
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Schedule);
        Assert.Equal(2, result.Schedule!.Patterns.Count);
        
        // Verify both caregivers
        Assert.Contains(result.Schedule.Patterns, p => p.CaregiverName.Contains("Alice"));
        Assert.Contains(result.Schedule.Patterns, p => p.CaregiverName.Contains("Carol"));
    }

    #endregion

    #region Test 2: Conflict Detection Integration

    [Fact]
    public async Task CreateSchedule_WithOverlapConflict_ReturnsConflictResponse()
    {
        // Arrange - Create existing schedule first
        var existingRequest = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(30),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(30),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(13, 0),
                    RecurrenceRule = "3 1 23456"
                }
            }
        };
        await _scheduleService.CreateScheduleAsync(existingRequest);

        // Arrange - Try to create overlapping schedule
        var conflictingRequest = new CreateScheduleRequest
        {
            ClientId = 2,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(30),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1, // Same caregiver
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(30),
                    StartTime = new TimeOnly(11, 0), // Overlaps
                    EndTime = new TimeOnly(15, 0),
                    RecurrenceRule = "3 1 23456"
                }
            }
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(conflictingRequest);

        // Assert
        Assert.False(result.Success);
        Assert.Null(result.Schedule);
        Assert.NotNull(result.Conflicts);
        Assert.True(result.Conflicts!.HasConflicts);
        Assert.Contains("conflict", result.Message!.ToLower());
    }

    [Fact]
    public async Task CreateSchedule_WithExpiredLicense_ReturnsComplianceConflict()
    {
        // Arrange - Caregiver 2 has expired license
        var request = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(7),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 2, // Expired license
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(7),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(13, 0),
                    RecurrenceRule = "3 1 23456"
                }
            }
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(request);

        // Assert
        Assert.False(result.Success);
        Assert.True(result.Conflicts!.HasConflicts);
        
        var conflicts = result.Conflicts.ConflictsByDate.Values.SelectMany(c => c).ToList();
        Assert.Contains(conflicts, c => c.ConflictType == "CaregiverComplianceExpired");
    }

    [Fact]
    public async Task CreateSchedule_WithUnavailableDays_ReturnsUnavailabilityConflict()
    {
        // Arrange - Schedule during Caregiver 1's vacation (days 10-15)
        var request = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(8),
            EndDate = DateTime.Today.AddDays(17),
            RecurrenceRule = "2 1 0",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(8),
                    EndDate = DateTime.Today.AddDays(17),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(13, 0),
                    RecurrenceRule = "2 1 0" // Daily
                }
            }
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(request);

        // Assert
        Assert.False(result.Success);
        Assert.True(result.Conflicts!.HasConflicts);
        
        var conflicts = result.Conflicts.ConflictsByDate.Values.SelectMany(c => c).ToList();
        Assert.Contains(conflicts, c => c.ConflictType == "CaregiverUnavailable");
    }

    [Fact]
    public async Task CreateSchedule_IgnoreConflicts_CreatesScheduleAnyway()
    {
        // Arrange - Create existing schedule
        var existingRequest = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(30),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(30),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(13, 0),
                    RecurrenceRule = "3 1 23456"
                }
            }
        };
        await _scheduleService.CreateScheduleAsync(existingRequest);

        // Arrange - Create overlapping schedule but with IgnoreConflicts = true
        var conflictingRequest = new CreateScheduleRequest
        {
            ClientId = 2,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(30),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(30),
                    StartTime = new TimeOnly(11, 0),
                    EndTime = new TimeOnly(15, 0),
                    RecurrenceRule = "3 1 23456"
                }
            },
            IgnoreConflicts = true // Force creation
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(conflictingRequest);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Schedule);
        
        // Verify it was actually created in database
        var dbSchedule = await _context.Schedules.FindAsync(result.Schedule!.ScheduleId);
        Assert.NotNull(dbSchedule);
    }

    #endregion

    #region Test 3: Data Validation

    [Fact]
    public async Task CreateSchedule_InvalidClientId_ThrowsException()
    {
        // Arrange
        var request = new CreateScheduleRequest
        {
            ClientId = 999, // Non-existent
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(7),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(7),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(13, 0),
                    RecurrenceRule = "3 1 23456"
                }
            }
        };

        // Act & Assert
        await Assert.ThrowsAnyAsync<Exception>(() => _scheduleService.CreateScheduleAsync(request));
    }

    [Fact]
    public async Task CreateSchedule_InvalidCaregiverId_ThrowsException()
    {
        // Arrange
        var request = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(7),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 999, // Non-existent
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(7),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(13, 0),
                    RecurrenceRule = "3 1 23456"
                }
            }
        };

        // Act & Assert
        await Assert.ThrowsAnyAsync<Exception>(() => _scheduleService.CreateScheduleAsync(request));
    }

    #endregion

    #region Test 4: Edge Cases

    [Fact]
    public async Task CreateSchedule_SingleDaySchedule_CreatesCorrectly()
    {
        // Arrange - Single day schedule
        var request = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(5),
            EndDate = DateTime.Today.AddDays(5), // Same day
            RecurrenceRule = "2 1 0",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(5),
                    EndDate = DateTime.Today.AddDays(5),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(13, 0),
                    RecurrenceRule = "2 1 0"
                }
            }
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Schedule);
    }

    [Fact]
    public async Task CreateSchedule_OvernightShift_CreatesCorrectly()
    {
        // Arrange - Overnight shift
        var request = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(30),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(30),
                    StartTime = new TimeOnly(22, 0),
                    EndTime = new TimeOnly(6, 0), // Next morning
                    ServiceType = "Overnight Care",
                    RecurrenceRule = "3 1 23456"
                }
            }
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Schedule);
        Assert.Equal(new TimeOnly(22, 0), result.Schedule!.Patterns[0].StartTime);
        Assert.Equal(new TimeOnly(6, 0), result.Schedule.Patterns[0].EndTime);
    }

    [Fact]
    public async Task CreateSchedule_WeekendOnlySchedule_CreatesCorrectly()
    {
        // Arrange - Weekend only
        var request = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(30),
            RecurrenceRule = "3 1 67", // Sat, Sun
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(30),
                    StartTime = new TimeOnly(10, 0),
                    EndTime = new TimeOnly(18, 0),
                    ServiceType = "Weekend Care",
                    RecurrenceRule = "3 1 67"
                }
            }
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Schedule);
    }

    [Fact]
    public async Task CreateSchedule_EveryOtherDayPattern_CreatesCorrectly()
    {
        // Arrange - Every 2 days
        var request = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(30),
            RecurrenceRule = "2 1", // Every 2 days
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(30),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(13, 0),
                    RecurrenceRule = "2 1"
                }
            }
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Schedule);
    }

    #endregion

    #region Test 5: Database Transaction Rollback

    [Fact]
    public async Task CreateSchedule_WithConflict_DoesNotPersistToDatabase()
    {
        // Arrange - Create existing schedule
        var existingRequest = new CreateScheduleRequest
        {
            ClientId = 1,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(7),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(7),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(13, 0),
                    RecurrenceRule = "3 1 23456"
                }
            }
        };
        var existingResult = await _scheduleService.CreateScheduleAsync(existingRequest);
        var initialScheduleCount = await _context.Schedules.CountAsync();

        // Arrange - Try to create conflicting schedule
        var conflictingRequest = new CreateScheduleRequest
        {
            ClientId = 2,
            StartDate = DateTime.Today.AddDays(1),
            EndDate = DateTime.Today.AddDays(7),
            RecurrenceRule = "3 1 23456",
            Patterns = new List<CreateSchedulePatternRequest>
            {
                new CreateSchedulePatternRequest
                {
                    CaregiverId = 1,
                    StartDate = DateTime.Today.AddDays(1),
                    EndDate = DateTime.Today.AddDays(7),
                    StartTime = new TimeOnly(11, 0),
                    EndTime = new TimeOnly(15, 0),
                    RecurrenceRule = "3 1 23456"
                }
            }
        };

        // Act
        var result = await _scheduleService.CreateScheduleAsync(conflictingRequest);

        // Assert - Schedule should NOT be created
        Assert.False(result.Success);
        
        var finalScheduleCount = await _context.Schedules.CountAsync();
        Assert.Equal(initialScheduleCount, finalScheduleCount); // Count unchanged
    }

    #endregion
}
