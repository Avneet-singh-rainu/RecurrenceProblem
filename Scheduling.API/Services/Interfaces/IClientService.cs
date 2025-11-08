using Scheduling.API.DTOs.Requests;
using Scheduling.API.DTOs.Responses;

namespace Scheduling.API.Services.Interfaces;

public interface IClientService
{
    Task<IEnumerable<ClientResponse>> GetAllClientsAsync();
    Task<ClientResponse?> GetClientByIdAsync(int clientId);
    Task<ClientResponse> CreateClientAsync(CreateClientRequest request);
    Task<ClientResponse?> UpdateClientAsync(int clientId, UpdateClientRequest request);
    Task<bool> DeleteClientAsync(int clientId);
}
