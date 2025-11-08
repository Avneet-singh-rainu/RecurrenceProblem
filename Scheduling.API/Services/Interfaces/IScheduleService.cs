using Scheduling.API.DTOs.Requests;
using Scheduling.API.DTOs.Responses;

namespace Scheduling.API.Services.Interfaces;

public interface IScheduleService
{
    Task<IEnumerable<ScheduleResponse>> GetAllSchedulesAsync();
    Task<ScheduleResponse?> GetScheduleByIdAsync(int scheduleId);
    Task<IEnumerable<ScheduleResponse>> GetSchedulesByClientIdAsync(int clientId);
    Task<MaterializedScheduleResponse?> GetMaterializedScheduleAsync(int scheduleId, DateTime startDate, DateTime endDate);
    Task<ScheduleCreationResponse> CreateScheduleAsync(CreateScheduleRequest request);
    Task<ScheduleResponse?> UpdateScheduleAsync(int scheduleId, UpdateScheduleRequest request);
    Task<ScheduleResponse?> UpdateSchedulePatternAsync(int patternId, UpdateSchedulePatternRequest request);
    Task<bool> DeleteScheduleAsync(int scheduleId);
    Task<bool> DeleteSchedulePatternAsync(int patternId, UpdateScope scope, DateTime? occurrenceDate = null);
}
