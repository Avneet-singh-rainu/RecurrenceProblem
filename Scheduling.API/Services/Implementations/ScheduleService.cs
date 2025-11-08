using Microsoft.EntityFrameworkCore;
using Scheduling.API.Data;
using Scheduling.API.Data.Entities;
using Scheduling.API.DTOs.Requests;
using Scheduling.API.DTOs.Responses;
using Scheduling.API.Services.Interfaces;
using Scheduling.API.Utilities;

namespace Scheduling.API.Services.Implementations;

public class ScheduleService : IScheduleService
{
    private readonly ApplicationDbContext _context;
    private readonly IConflictDetectionService _conflictDetectionService;

    public ScheduleService(ApplicationDbContext context, IConflictDetectionService conflictDetectionService)
    {
        _context = context;
        _conflictDetectionService = conflictDetectionService;
    }

    public async Task<IEnumerable<ScheduleResponse>> GetAllSchedulesAsync()
    {
        var schedules = await _context.Schedules
            .Include(s => s.Client)
            .Include(s => s.Patterns)
            .ThenInclude(p => p.Caregiver)
            .OrderBy(s => s.StartDate)
            .ToListAsync();

        return schedules.Select(MapToResponse);
    }

    public async Task<ScheduleResponse?> GetScheduleByIdAsync(int scheduleId)
    {
        var schedule = await _context.Schedules
            .Include(s => s.Client)
            .Include(s => s.Patterns)
            .ThenInclude(p => p.Caregiver)
            .FirstOrDefaultAsync(s => s.ScheduleId == scheduleId);

        return schedule != null ? MapToResponse(schedule) : null;
    }

    public async Task<IEnumerable<ScheduleResponse>> GetSchedulesByClientIdAsync(int clientId)
    {
        var schedules = await _context.Schedules
            .Include(s => s.Client)
            .Include(s => s.Patterns)
            .ThenInclude(p => p.Caregiver)
            .Where(s => s.ClientId == clientId)
            .OrderBy(s => s.StartDate)
            .ToListAsync();

        return schedules.Select(MapToResponse);
    }

    public async Task<MaterializedScheduleResponse?> GetMaterializedScheduleAsync(
        int scheduleId, 
        DateTime startDate, 
        DateTime endDate)
    {
        var schedule = await _context.Schedules
            .Include(s => s.Client)
            .Include(s => s.Patterns)
            .ThenInclude(p => p.Caregiver)
            .FirstOrDefaultAsync(s => s.ScheduleId == scheduleId);

        if (schedule == null) return null;

        var occurrences = new List<ScheduleOccurrenceResponse>();

        foreach (var pattern in schedule.Patterns)
        {
            var patternStart = startDate > schedule.StartDate ? startDate : schedule.StartDate;
            var patternEnd = schedule.EndDate.HasValue && schedule.EndDate.Value < endDate 
                ? schedule.EndDate.Value 
                : endDate;

            var dates = RecurrenceMaterializer.Materialize(patternStart, patternEnd, pattern.RecurrenceRule);

            foreach (var date in dates)
            {
                occurrences.Add(new ScheduleOccurrenceResponse
                {
                    OccurrenceDate = date,
                    PatternId = pattern.PatternId,
                    CaregiverId = pattern.CaregiverId,
                    CaregiverName = $"{pattern.Caregiver.FirstName} {pattern.Caregiver.LastName}",
                    StartTime = pattern.StartTime,
                    EndTime = pattern.EndTime,
                    Hours = TimeCalculations.CalculateHours(pattern.StartTime, pattern.EndTime),
                    Notes = pattern.Notes
                });
            }
        }

        return new MaterializedScheduleResponse
        {
            ScheduleId = schedule.ScheduleId,
            ClientId = schedule.ClientId,
            ClientName = $"{schedule.Client.FirstName} {schedule.Client.LastName}",
            Occurrences = occurrences.OrderBy(o => o.OccurrenceDate).ThenBy(o => o.StartTime).ToList()
        };
    }

    public async Task<ScheduleCreationResponse> CreateScheduleAsync(CreateScheduleRequest request)
    {
        // Check for conflicts before creating schedule
        if (!request.IgnoreConflicts)
        {
            var conflictRequest = new ConflictDetectionRequest
            {
                ClientId = request.ClientId,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Patterns = request.Patterns.Select(p => new PatternForConflictCheck
                {
                    CaregiverId = p.CaregiverId,
                    StartTime = p.StartTime,
                    EndTime = p.EndTime,
                    RecurrenceRule = p.RecurrenceRule
                }).ToList()
            };

            var conflicts = await _conflictDetectionService.DetectConflictsAsync(conflictRequest);

            if (conflicts.HasConflicts)
            {
                // Return conflicts instead of throwing exception
                return new ScheduleCreationResponse
                {
                    Success = false,
                    Conflicts = conflicts,
                    Message = "Schedule conflicts detected. Set 'ignoreConflicts: true' to force creation."
                };
            }
        }

        var schedule = new Schedule
        {
            ClientId = request.ClientId,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            RecurrenceRule = request.RecurrenceRule,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var patternRequest in request.Patterns)
        {
            var pattern = new SchedulePattern
            {
                CaregiverId = patternRequest.CaregiverId,
                StartDate = patternRequest.StartDate,
                EndDate = patternRequest.EndDate,
                StartTime = patternRequest.StartTime,
                EndTime = patternRequest.EndTime,
                ServiceType = patternRequest.ServiceType,
                RecurrenceRule = patternRequest.RecurrenceRule,
                HourlyRate = patternRequest.HourlyRate,
                IsActive = patternRequest.IsActive,
                Notes = patternRequest.Notes,
                CreatedAt = DateTime.UtcNow
            };

            schedule.Patterns.Add(pattern);
        }

        _context.Schedules.Add(schedule);
        await _context.SaveChangesAsync();

        // Reload with navigation properties
        var createdSchedule = await GetScheduleByIdAsync(schedule.ScheduleId);
        
        return new ScheduleCreationResponse
        {
            Success = true,
            Schedule = createdSchedule,
            Message = "Schedule created successfully"
        };
    }

    public async Task<ScheduleResponse?> UpdateScheduleAsync(int scheduleId, UpdateScheduleRequest request)
    {
        var schedule = await _context.Schedules
            .Include(s => s.Patterns)
            .FirstOrDefaultAsync(s => s.ScheduleId == scheduleId);

        if (schedule == null) return null;

        switch (request.Scope)
        {
            case UpdateScope.AllOccurrences:
                if (request.StartDate.HasValue) schedule.StartDate = request.StartDate.Value;
                if (request.EndDate.HasValue) schedule.EndDate = request.EndDate;
                break;

            case UpdateScope.ThisAndForward:
                if (!request.OccurrenceDate.HasValue)
                    throw new ArgumentException("OccurrenceDate is required for ThisAndForward scope");

                // Split: keep old schedule until occurrence date, create new for forward
                schedule.EndDate = request.OccurrenceDate.Value.AddDays(-1);

                var newSchedule = new Schedule
                {
                    ClientId = schedule.ClientId,
                    StartDate = request.OccurrenceDate.Value,
                    EndDate = request.EndDate ?? schedule.EndDate,
                    CreatedAt = DateTime.UtcNow
                };

                foreach (var oldPattern in schedule.Patterns)
                {
                    newSchedule.Patterns.Add(new SchedulePattern
                    {
                        CaregiverId = oldPattern.CaregiverId,
                        StartDate = request.OccurrenceDate.Value,
                        EndDate = newSchedule.EndDate ?? oldPattern.EndDate,
                        StartTime = oldPattern.StartTime,
                        EndTime = oldPattern.EndTime,
                        ServiceType = oldPattern.ServiceType,
                        RecurrenceRule = oldPattern.RecurrenceRule,
                        HourlyRate = oldPattern.HourlyRate,
                        IsActive = oldPattern.IsActive,
                        Notes = oldPattern.Notes,
                        CreatedAt = DateTime.UtcNow
                    });
                }

                _context.Schedules.Add(newSchedule);
                break;

            case UpdateScope.ThisOnly:
                throw new NotImplementedException("ThisOnly updates require creating an exception record (future enhancement)");
        }

        schedule.ModifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return await GetScheduleByIdAsync(scheduleId);
    }

    public async Task<ScheduleResponse?> UpdateSchedulePatternAsync(int patternId, UpdateSchedulePatternRequest request)
    {
        var pattern = await _context.SchedulePatterns
            .Include(p => p.Schedule)
            .FirstOrDefaultAsync(p => p.PatternId == patternId);

        if (pattern == null) return null;

        switch (request.Scope)
        {
            case UpdateScope.AllOccurrences:
                if (request.CaregiverId.HasValue) pattern.CaregiverId = request.CaregiverId.Value;
                if (request.StartDate.HasValue) pattern.StartDate = request.StartDate.Value;
                if (request.EndDate.HasValue) pattern.EndDate = request.EndDate.Value;
                if (request.StartTime.HasValue) pattern.StartTime = request.StartTime.Value;
                if (request.EndTime.HasValue) pattern.EndTime = request.EndTime.Value;
                if (request.ServiceType != null) pattern.ServiceType = request.ServiceType;
                if (request.RecurrenceRule != null) pattern.RecurrenceRule = request.RecurrenceRule;
                if (request.HourlyRate.HasValue) pattern.HourlyRate = request.HourlyRate.Value;
                if (request.IsActive.HasValue) pattern.IsActive = request.IsActive.Value;
                if (request.Notes != null) pattern.Notes = request.Notes;
                break;

            case UpdateScope.ThisAndForward:
                if (!request.OccurrenceDate.HasValue)
                    throw new ArgumentException("OccurrenceDate is required for ThisAndForward scope");

                // Split schedule at occurrence date
                var schedule = pattern.Schedule;
                schedule.EndDate = request.OccurrenceDate.Value.AddDays(-1);

                var newSchedule = new Schedule
                {
                    ClientId = schedule.ClientId,
                    StartDate = request.OccurrenceDate.Value,
                    EndDate = schedule.EndDate,
                    CreatedAt = DateTime.UtcNow
                };

                // Copy all patterns to new schedule
                foreach (var oldPattern in schedule.Patterns)
                {
                    var newPattern = new SchedulePattern
                    {
                        CaregiverId = oldPattern.PatternId == patternId && request.CaregiverId.HasValue 
                            ? request.CaregiverId.Value 
                            : oldPattern.CaregiverId,
                        StartDate = oldPattern.PatternId == patternId && request.StartDate.HasValue 
                            ? request.StartDate.Value 
                            : request.OccurrenceDate.Value,
                        EndDate = oldPattern.PatternId == patternId && request.EndDate.HasValue 
                            ? request.EndDate.Value 
                            : oldPattern.EndDate,
                        StartTime = oldPattern.PatternId == patternId && request.StartTime.HasValue 
                            ? request.StartTime.Value 
                            : oldPattern.StartTime,
                        EndTime = oldPattern.PatternId == patternId && request.EndTime.HasValue 
                            ? request.EndTime.Value 
                            : oldPattern.EndTime,
                        ServiceType = oldPattern.PatternId == patternId && request.ServiceType != null 
                            ? request.ServiceType 
                            : oldPattern.ServiceType,
                        RecurrenceRule = oldPattern.PatternId == patternId && request.RecurrenceRule != null 
                            ? request.RecurrenceRule 
                            : oldPattern.RecurrenceRule,
                        HourlyRate = oldPattern.PatternId == patternId && request.HourlyRate.HasValue 
                            ? request.HourlyRate.Value 
                            : oldPattern.HourlyRate,
                        IsActive = oldPattern.PatternId == patternId && request.IsActive.HasValue 
                            ? request.IsActive.Value 
                            : oldPattern.IsActive,
                        Notes = oldPattern.PatternId == patternId && request.Notes != null 
                            ? request.Notes 
                            : oldPattern.Notes,
                        CreatedAt = DateTime.UtcNow
                    };

                    newSchedule.Patterns.Add(newPattern);
                }

                _context.Schedules.Add(newSchedule);
                break;

            case UpdateScope.ThisOnly:
                if (!request.OccurrenceDate.HasValue)
                    throw new ArgumentException("OccurrenceDate is required for ThisOnly scope");

                var occDate = request.OccurrenceDate.Value;
                var originalEndDate = pattern.EndDate; // Save original end date before modifying
                
                // Part 1: Keep original pattern but end it one day before occurrence (if pattern starts before)
                if (pattern.StartDate < occDate)
                {
                    pattern.EndDate = occDate.AddDays(-1);
                    pattern.ModifiedAt = DateTime.UtcNow;
                }
                else if (pattern.StartDate == occDate && originalEndDate == occDate)
                {
                    // Single day pattern matching the occurrence - just modify it in place
                    if (request.CaregiverId.HasValue) pattern.CaregiverId = request.CaregiverId.Value;
                    if (request.StartDate.HasValue) pattern.StartDate = request.StartDate.Value;
                    if (request.EndDate.HasValue) pattern.EndDate = request.EndDate.Value;
                    if (request.StartTime.HasValue) pattern.StartTime = request.StartTime.Value;
                    if (request.EndTime.HasValue) pattern.EndTime = request.EndTime.Value;
                    if (request.ServiceType != null) pattern.ServiceType = request.ServiceType;
                    if (request.RecurrenceRule != null) pattern.RecurrenceRule = request.RecurrenceRule;
                    if (request.HourlyRate.HasValue) pattern.HourlyRate = request.HourlyRate.Value;
                    if (request.IsActive.HasValue) pattern.IsActive = request.IsActive.Value;
                    if (request.Notes != null) pattern.Notes = request.Notes;
                    pattern.ModifiedAt = DateTime.UtcNow;
                    break;
                }
                else
                {
                    // Pattern starts on occurrence but extends beyond - keep it but start after occurrence
                    pattern.StartDate = occDate.AddDays(1);
                    pattern.ModifiedAt = DateTime.UtcNow;
                }

                // Part 2: Create new pattern for this occurrence only (single day)
                var thisOnlyPattern = new SchedulePattern
                {
                    ScheduleId = pattern.ScheduleId,
                    CaregiverId = request.CaregiverId ?? pattern.CaregiverId,
                    StartDate = occDate,
                    EndDate = occDate,
                    StartTime = request.StartTime ?? pattern.StartTime,
                    EndTime = request.EndTime ?? pattern.EndTime,
                    ServiceType = request.ServiceType ?? pattern.ServiceType,
                    RecurrenceRule = "1 1 0", // Single occurrence
                    HourlyRate = request.HourlyRate ?? pattern.HourlyRate,
                    IsActive = request.IsActive ?? pattern.IsActive,
                    Notes = request.Notes ?? pattern.Notes,
                    CreatedAt = DateTime.UtcNow
                };
                _context.SchedulePatterns.Add(thisOnlyPattern);

                // Part 3: Create new pattern for dates after occurrence (if original pattern extended beyond)
                if (originalEndDate > occDate)
                {
                    var afterPattern = new SchedulePattern
                    {
                        ScheduleId = pattern.ScheduleId,
                        CaregiverId = pattern.CaregiverId,
                        StartDate = occDate.AddDays(1),
                        EndDate = originalEndDate, // Use original end date
                        StartTime = pattern.StartTime,
                        EndTime = pattern.EndTime,
                        ServiceType = pattern.ServiceType,
                        RecurrenceRule = pattern.RecurrenceRule,
                        HourlyRate = pattern.HourlyRate,
                        IsActive = pattern.IsActive,
                        Notes = pattern.Notes,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.SchedulePatterns.Add(afterPattern);
                }
                break;
        }

        pattern.ModifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return await GetScheduleByIdAsync(pattern.ScheduleId);
    }

    public async Task<bool> DeleteScheduleAsync(int scheduleId)
    {
        var schedule = await _context.Schedules.FindAsync(scheduleId);
        if (schedule == null) return false;

        _context.Schedules.Remove(schedule);
        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<bool> DeleteSchedulePatternAsync(int patternId, UpdateScope scope, DateTime? occurrenceDate = null)
    {
        var pattern = await _context.SchedulePatterns
            .Include(p => p.Schedule)
            .FirstOrDefaultAsync(p => p.PatternId == patternId);

        if (pattern == null) return false;

        switch (scope)
        {
            case UpdateScope.AllOccurrences:
                _context.SchedulePatterns.Remove(pattern);
                break;

            case UpdateScope.ThisAndForward:
                if (!occurrenceDate.HasValue)
                    throw new ArgumentException("OccurrenceDate is required for ThisAndForward scope");

                // End the schedule pattern before the occurrence date
                pattern.Schedule.EndDate = occurrenceDate.Value.AddDays(-1);
                break;

            case UpdateScope.ThisOnly:
                if (!occurrenceDate.HasValue)
                    throw new ArgumentException("OccurrenceDate is required for ThisOnly scope");

                var occDate = occurrenceDate.Value;
                
                // Part 1: Keep original pattern but end it one day before occurrence
                if (pattern.StartDate < occDate)
                {
                    pattern.EndDate = occDate.AddDays(-1);
                    pattern.ModifiedAt = DateTime.UtcNow;
                }
                else if (pattern.StartDate == occDate && pattern.EndDate == occDate)
                {
                    // Single day pattern - just delete it
                    _context.SchedulePatterns.Remove(pattern);
                    break;
                }

                // Part 2: Create new pattern for dates after occurrence (if exists)
                if (pattern.EndDate > occDate)
                {
                    var afterPattern = new SchedulePattern
                    {
                        ScheduleId = pattern.ScheduleId,
                        CaregiverId = pattern.CaregiverId,
                        StartDate = occDate.AddDays(1),
                        EndDate = pattern.EndDate,
                        StartTime = pattern.StartTime,
                        EndTime = pattern.EndTime,
                        ServiceType = pattern.ServiceType,
                        RecurrenceRule = pattern.RecurrenceRule,
                        HourlyRate = pattern.HourlyRate,
                        IsActive = pattern.IsActive,
                        Notes = pattern.Notes,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.SchedulePatterns.Add(afterPattern);
                }
                break;
        }

        await _context.SaveChangesAsync();
        return true;
    }

    private static ScheduleResponse MapToResponse(Schedule schedule)
    {
        return new ScheduleResponse
        {
            ScheduleId = schedule.ScheduleId,
            ClientId = schedule.ClientId,
            ClientName = $"{schedule.Client.FirstName} {schedule.Client.LastName}",
            StartDate = schedule.StartDate,
            EndDate = schedule.EndDate,
            RecurrenceRule = schedule.RecurrenceRule,
            IsActive = schedule.IsActive,
            Patterns = schedule.Patterns.Select(p => new SchedulePatternResponse
            {
                PatternId = p.PatternId,
                ScheduleId = p.ScheduleId,
                CaregiverId = p.CaregiverId,
                CaregiverName = $"{p.Caregiver.FirstName} {p.Caregiver.LastName}",
                StartDate = p.StartDate,
                EndDate = p.EndDate,
                StartTime = p.StartTime,
                EndTime = p.EndTime,
                ServiceType = p.ServiceType,
                HoursPerOccurrence = TimeCalculations.CalculateHours(p.StartTime, p.EndTime),
                RecurrenceRule = p.RecurrenceRule,
                RecurrenceDescription = RecurrenceMaterializer.GetRecurrenceDescription(p.RecurrenceRule),
                HourlyRate = p.HourlyRate,
                IsActive = p.IsActive,
                Notes = p.Notes,
                CreatedAt = p.CreatedAt,
                ModifiedAt = p.ModifiedAt
            }).ToList(),
            CreatedAt = schedule.CreatedAt,
            ModifiedAt = schedule.ModifiedAt
        };
    }
}
