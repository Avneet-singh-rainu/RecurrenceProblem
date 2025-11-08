using Scheduling.API.DTOs.Requests;
using Scheduling.API.DTOs.Responses;

namespace Scheduling.API.Services.Interfaces;

public interface ICaregiverService
{
    Task<IEnumerable<CaregiverResponse>> GetAllCaregiversAsync();
    Task<CaregiverResponse?> GetCaregiverByIdAsync(int caregiverId);
    Task<IEnumerable<CaregiverResponse>> GetActiveCaregiversAsync();
    Task<CaregiverResponse> CreateCaregiverAsync(CreateCaregiverRequest request);
    Task<CaregiverResponse?> UpdateCaregiverAsync(int caregiverId, UpdateCaregiverRequest request);
    Task<bool> DeleteCaregiverAsync(int caregiverId);
}
