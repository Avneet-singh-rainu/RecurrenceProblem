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

        List<PatternForConflictCheck> patternForConflictCheck = pattern;




        var scheduleId = pattern.ScheduleId;
        var originalStartDate = pattern.StartDate;
        var originalEndDate = pattern.EndDate;

        var conflictRequest = new ConflictDetectionRequest
        {
            patternId = patternId,
            request = request,
            Patterns = patternForConflictCheck,
            ScheduleId = pattern.ScheduleId
        };


        var conflicts = await _conflictDetectionService.DetectConflictsAsync(conflictRequest);

        switch (request.Scope)
        {
            case UpdateScope.AllOccurrences:
                // Get ALL patterns for this schedule
                var allPatternsInSchedule = await _context.SchedulePatterns
                    .Where(p => p.ScheduleId == scheduleId)
                    .ToListAsync();

                // Delete ALL existing patterns for this schedule
                _context.SchedulePatterns.RemoveRange(allPatternsInSchedule);

                // Create ONE new unified pattern with updated values
                var unifiedPattern = new SchedulePattern
                {
                    ScheduleId = scheduleId,
                    CaregiverId = request.CaregiverId ?? pattern.CaregiverId,
                    StartDate = originalStartDate,
                    EndDate = originalEndDate,
                    StartTime = request.StartTime ?? pattern.StartTime,
                    EndTime = request.EndTime ?? pattern.EndTime,
                    ServiceType = request.ServiceType ?? pattern.ServiceType,
                    RecurrenceRule = request.RecurrenceRule ?? pattern.RecurrenceRule,
                    HourlyRate = request.HourlyRate ?? pattern.HourlyRate,
                    IsActive = request.IsActive ?? pattern.IsActive,
                    Notes = request.Notes ?? pattern.Notes,
                    CreatedAt = DateTime.UtcNow
                };

                _context.SchedulePatterns.Add(unifiedPattern);
                break;

            case UpdateScope.ThisAndForward:
                if (!request.OccurrenceDate.HasValue)
                    throw new ArgumentException("OccurrenceDate is required for ThisAndForward scope");

                var occurrenceDateForward = request.OccurrenceDate.Value;
                var dayBeforeForward = occurrenceDateForward.AddDays(-1);

                // Get ALL patterns in this schedule
                var allPatternsForward = await _context.SchedulePatterns
                    .Where(p => p.ScheduleId == scheduleId)
                    .OrderBy(p => p.StartDate)
                    .ToListAsync();

                // Delete ALL patterns in this schedule
                _context.SchedulePatterns.RemoveRange(allPatternsForward);

                // Recreate patterns: keep "before" parts and combine all "forward" parts into ONE pattern
                DateTime? forwardStartDate = null;
                DateTime? forwardEndDate = null;

                foreach (var p in allPatternsForward)
                {
                    // Pattern ends BEFORE occurrence → keep it as-is with original settings
                    if (p.EndDate < occurrenceDateForward)
                    {
                        var beforePattern = new SchedulePattern
                        {
                            ScheduleId = scheduleId,
                            CaregiverId = p.CaregiverId,
                            StartDate = p.StartDate,
                            EndDate = p.EndDate,
                            StartTime = p.StartTime,
                            EndTime = p.EndTime,
                            ServiceType = p.ServiceType,
                            RecurrenceRule = p.RecurrenceRule,
                            HourlyRate = p.HourlyRate,
                            IsActive = p.IsActive,
                            Notes = p.Notes,
                            CreatedAt = DateTime.UtcNow
                        };
                        _context.SchedulePatterns.Add(beforePattern);
                    }
                    // Pattern SPANS occurrence → keep "before" part, track forward range
                    else if (p.StartDate < occurrenceDateForward && p.EndDate >= occurrenceDateForward)
                    {
                        // Create "before" part with original settings
                        var spanBeforePattern = new SchedulePattern
                        {
                            ScheduleId = scheduleId,
                            CaregiverId = p.CaregiverId,
                            StartDate = p.StartDate,
                            EndDate = dayBeforeForward,
                            StartTime = p.StartTime,
                            EndTime = p.EndTime,
                            ServiceType = p.ServiceType,
                            RecurrenceRule = p.RecurrenceRule,
                            HourlyRate = p.HourlyRate,
                            IsActive = p.IsActive,
                            Notes = p.Notes,
                            CreatedAt = DateTime.UtcNow
                        };
                        _context.SchedulePatterns.Add(spanBeforePattern);

                        // Track forward range
                        if (!forwardStartDate.HasValue || occurrenceDateForward < forwardStartDate.Value)
                            forwardStartDate = occurrenceDateForward;
                        if (!forwardEndDate.HasValue || p.EndDate > forwardEndDate.Value)
                            forwardEndDate = p.EndDate;
                    }
                    // Pattern starts ON OR AFTER occurrence → track for combined forward pattern
                    else if (p.StartDate >= occurrenceDateForward)
                    {
                        if (!forwardStartDate.HasValue || p.StartDate < forwardStartDate.Value)
                            forwardStartDate = p.StartDate;
                        if (!forwardEndDate.HasValue || p.EndDate > forwardEndDate.Value)
                            forwardEndDate = p.EndDate;
                    }
                }

                // Create ONE combined forward pattern with NEW settings
                if (forwardStartDate.HasValue && forwardEndDate.HasValue)
                {
                    var combinedForwardPattern = new SchedulePattern
                    {
                        ScheduleId = scheduleId,
                        CaregiverId = request.CaregiverId ?? pattern.CaregiverId,
                        StartDate = forwardStartDate.Value,
                        EndDate = forwardEndDate.Value,
                        StartTime = request.StartTime ?? pattern.StartTime,
                        EndTime = request.EndTime ?? pattern.EndTime,
                        ServiceType = request.ServiceType ?? pattern.ServiceType,
                        RecurrenceRule = request.RecurrenceRule ?? pattern.RecurrenceRule,
                        HourlyRate = request.HourlyRate ?? pattern.HourlyRate,
                        IsActive = request.IsActive ?? pattern.IsActive,
                        Notes = request.Notes ?? pattern.Notes,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.SchedulePatterns.Add(combinedForwardPattern);
                }
                break;

            case UpdateScope.ThisOnly:
                if (!request.OccurrenceDate.HasValue)
                    throw new ArgumentException("OccurrenceDate is required for ThisOnly scope");

                var occDate = request.OccurrenceDate.Value;
                var dayBefore = occDate.AddDays(-1);
                var dayAfter = occDate.AddDays(1);

                // Check if this is a single-day pattern matching the occurrence
                if (pattern.StartDate == occDate && originalEndDate == occDate)
                {
                    // Single day pattern - just update it in place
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
                }
                else
                {
                    // Multi-day pattern - delete original and create up to 3 new patterns

                    // Delete the original pattern
                    _context.SchedulePatterns.Remove(pattern);

                    // Part 1: "Before" pattern (if original starts before occurrence)
                    if (pattern.StartDate < occDate)
                    {
                        var beforePatternOnly = new SchedulePattern
                        {
                            ScheduleId = scheduleId,
                            CaregiverId = pattern.CaregiverId,
                            StartDate = pattern.StartDate,
                            EndDate = dayBefore,
                            StartTime = pattern.StartTime,
                            EndTime = pattern.EndTime,
                            ServiceType = pattern.ServiceType,
                            RecurrenceRule = pattern.RecurrenceRule,
                            HourlyRate = pattern.HourlyRate,
                            IsActive = pattern.IsActive,
                            Notes = pattern.Notes,
                            CreatedAt = DateTime.UtcNow
                        };
                        _context.SchedulePatterns.Add(beforePatternOnly);
                    }

                    // Part 2: "This occurrence" pattern (single day with updated values)
                    var thisOnlyPattern = new SchedulePattern
                    {
                        ScheduleId = scheduleId,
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

                    // Part 3: "After" pattern (if original extends beyond occurrence)
                    if (originalEndDate > occDate)
                    {
                        var afterPatternOnly = new SchedulePattern
                        {
                            ScheduleId = scheduleId,
                            CaregiverId = pattern.CaregiverId,
                            StartDate = dayAfter,
                            EndDate = originalEndDate,
                            StartTime = pattern.StartTime,
                            EndTime = pattern.EndTime,
                            ServiceType = pattern.ServiceType,
                            RecurrenceRule = pattern.RecurrenceRule,
                            HourlyRate = pattern.HourlyRate,
                            IsActive = pattern.IsActive,
                            Notes = pattern.Notes,
                            CreatedAt = DateTime.UtcNow
                        };
                        _context.SchedulePatterns.Add(afterPatternOnly);
                    }
                }
                break;
        }

        await _context.SaveChangesAsync();

        // Return the updated schedule
        return await GetScheduleByIdAsync(scheduleId);
    }


    //public async Task<ScheduleResponse?> UpdateSchedulePatternAsync(int patternId, UpdateSchedulePatternRequest request)
    //{
    //    var pattern = await _context.SchedulePatterns
    //        .Include(p => p.Schedule)
    //        .FirstOrDefaultAsync(p => p.PatternId == patternId);

    //    if (pattern == null) return null;

    //    switch (request.Scope)
    //    {
    //        case UpdateScope.AllOccurrences:
    //            if (request.CaregiverId.HasValue) pattern.CaregiverId = request.CaregiverId.Value;
    //            if (request.StartDate.HasValue) pattern.StartDate = request.StartDate.Value;
    //            if (request.EndDate.HasValue) pattern.EndDate = request.EndDate.Value;
    //            if (request.StartTime.HasValue) pattern.StartTime = request.StartTime.Value;
    //            if (request.EndTime.HasValue) pattern.EndTime = request.EndTime.Value;
    //            if (request.ServiceType != null) pattern.ServiceType = request.ServiceType;
    //            if (request.RecurrenceRule != null) pattern.RecurrenceRule = request.RecurrenceRule;
    //            if (request.HourlyRate.HasValue) pattern.HourlyRate = request.HourlyRate.Value;
    //            if (request.IsActive.HasValue) pattern.IsActive = request.IsActive.Value;
    //            if (request.Notes != null) pattern.Notes = request.Notes;
    //            break;

    //        case UpdateScope.ThisAndForward:
    //            if (!request.OccurrenceDate.HasValue)
    //                throw new ArgumentException("OccurrenceDate is required for ThisAndForward scope");

    //            // Save original pattern dates before modification
    //            var originalPatternEndDate = pattern.EndDate;
    //            var occurrenceDate = request.OccurrenceDate.Value;

    //            // Step 1: End the old pattern one day before the occurrence
    //            pattern.EndDate = occurrenceDate.AddDays(-1);
    //            pattern.ModifiedAt = DateTime.UtcNow;

    //            // Step 2: Create new pattern for this and future occurrences (same schedule)
    //            var newPattern = new SchedulePattern
    //            {
    //                ScheduleId = pattern.ScheduleId, // Keep in same schedule
    //                CaregiverId = request.CaregiverId ?? pattern.CaregiverId,
    //                StartDate = occurrenceDate, // Start from occurrence date
    //                EndDate = request.EndDate ?? originalPatternEndDate, // Use requested or original end date
    //                StartTime = request.StartTime ?? pattern.StartTime,
    //                EndTime = request.EndTime ?? pattern.EndTime,
    //                ServiceType = request.ServiceType ?? pattern.ServiceType,
    //                RecurrenceRule = request.RecurrenceRule ?? pattern.RecurrenceRule,
    //                HourlyRate = request.HourlyRate ?? pattern.HourlyRate,
    //                IsActive = request.IsActive ?? pattern.IsActive,
    //                Notes = request.Notes ?? pattern.Notes,
    //                CreatedAt = DateTime.UtcNow
    //            };

    //            _context.SchedulePatterns.Add(newPattern);
    //            break;

    //        case UpdateScope.ThisOnly:
    //            if (!request.OccurrenceDate.HasValue)
    //                throw new ArgumentException("OccurrenceDate is required for ThisOnly scope");

    //            var occDate = request.OccurrenceDate.Value;
    //            var originalEndDate = pattern.EndDate; // Save original end date before modifying

    //            // Part 1: Keep original pattern but end it one day before occurrence (if pattern starts before)
    //            if (pattern.StartDate < occDate)
    //            {
    //                pattern.EndDate = occDate.AddDays(-1);
    //                pattern.ModifiedAt = DateTime.UtcNow;
    //            }
    //            else if (pattern.StartDate == occDate && originalEndDate == occDate)
    //            {
    //                // Single day pattern matching the occurrence - just modify it in place
    //                if (request.CaregiverId.HasValue) pattern.CaregiverId = request.CaregiverId.Value;
    //                if (request.StartDate.HasValue) pattern.StartDate = request.StartDate.Value;
    //                if (request.EndDate.HasValue) pattern.EndDate = request.EndDate.Value;
    //                if (request.StartTime.HasValue) pattern.StartTime = request.StartTime.Value;
    //                if (request.EndTime.HasValue) pattern.EndTime = request.EndTime.Value;
    //                if (request.ServiceType != null) pattern.ServiceType = request.ServiceType;
    //                if (request.RecurrenceRule != null) pattern.RecurrenceRule = request.RecurrenceRule;
    //                if (request.HourlyRate.HasValue) pattern.HourlyRate = request.HourlyRate.Value;
    //                if (request.IsActive.HasValue) pattern.IsActive = request.IsActive.Value;
    //                if (request.Notes != null) pattern.Notes = request.Notes;
    //                pattern.ModifiedAt = DateTime.UtcNow;
    //                break;
    //            }
    //            else
    //            {
    //                // Pattern starts on occurrence but extends beyond - keep it but start after occurrence
    //                pattern.StartDate = occDate.AddDays(1);
    //                pattern.ModifiedAt = DateTime.UtcNow;
    //            }

    //            // Part 2: Create new pattern for this occurrence only (single day)
    //            var thisOnlyPattern = new SchedulePattern
    //            {
    //                ScheduleId = pattern.ScheduleId,
    //                CaregiverId = request.CaregiverId ?? pattern.CaregiverId,
    //                StartDate = occDate,
    //                EndDate = occDate,
    //                StartTime = request.StartTime ?? pattern.StartTime,
    //                EndTime = request.EndTime ?? pattern.EndTime,
    //                ServiceType = request.ServiceType ?? pattern.ServiceType,
    //                RecurrenceRule = "1 1 0", // Single occurrence
    //                HourlyRate = request.HourlyRate ?? pattern.HourlyRate,
    //                IsActive = request.IsActive ?? pattern.IsActive,
    //                Notes = request.Notes ?? pattern.Notes,
    //                CreatedAt = DateTime.UtcNow
    //            };
    //            _context.SchedulePatterns.Add(thisOnlyPattern);

    //            // Part 3: Create new pattern for dates after occurrence (if original pattern extended beyond)
    //            if (originalEndDate > occDate)
    //            {
    //                var afterPattern = new SchedulePattern
    //                {
    //                    ScheduleId = pattern.ScheduleId,
    //                    CaregiverId = pattern.CaregiverId,
    //                    StartDate = occDate.AddDays(1),
    //                    EndDate = originalEndDate, // Use original end date
    //                    StartTime = pattern.StartTime,
    //                    EndTime = pattern.EndTime,
    //                    ServiceType = pattern.ServiceType,
    //                    RecurrenceRule = pattern.RecurrenceRule,
    //                    HourlyRate = pattern.HourlyRate,
    //                    IsActive = pattern.IsActive,
    //                    Notes = pattern.Notes,
    //                    CreatedAt = DateTime.UtcNow
    //                };
    //                _context.SchedulePatterns.Add(afterPattern);
    //            }
    //            break;
    //    }

    //    pattern.ModifiedAt = DateTime.UtcNow;
    //    await _context.SaveChangesAsync();

    //    return await GetScheduleByIdAsync(pattern.ScheduleId);
    //}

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
