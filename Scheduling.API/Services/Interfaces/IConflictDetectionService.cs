using Scheduling.API.DTOs.Requests;
using Scheduling.API.DTOs.Responses;

namespace Scheduling.API.Services.Interfaces;

public interface IConflictDetectionService
{
    Task<ConflictDetectionResponse> DetectConflictsAsync(ConflictDetectionRequest request);
}
