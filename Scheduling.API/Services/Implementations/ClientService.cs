using Microsoft.EntityFrameworkCore;
using Scheduling.API.Data;
using Scheduling.API.Data.Entities;
using Scheduling.API.DTOs.Requests;
using Scheduling.API.DTOs.Responses;
using Scheduling.API.Services.Interfaces;

namespace Scheduling.API.Services.Implementations;

public class ClientService : IClientService
{
    private readonly ApplicationDbContext _context;

    public ClientService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<ClientResponse>> GetAllClientsAsync()
    {
        var clients = await _context.Clients
            .OrderBy(c => c.LastName)
            .ThenBy(c => c.FirstName)
            .ToListAsync();

        return clients.Select(MapToResponse);
    }

    public async Task<ClientResponse?> GetClientByIdAsync(int clientId)
    {
        var client = await _context.Clients.FindAsync(clientId);
        return client != null ? MapToResponse(client) : null;
    }

    public async Task<ClientResponse> CreateClientAsync(CreateClientRequest request)
    {
        var client = new Client
        {
            FirstName = request.FirstName,
            LastName = request.LastName,
            Address = request.Address,
            City = request.City,
            State = request.State,
            ZipCode = request.ZipCode,
            Phone = request.Phone,
            Email = request.Email,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _context.Clients.Add(client);
        await _context.SaveChangesAsync();

        return MapToResponse(client);
    }

    public async Task<ClientResponse?> UpdateClientAsync(int clientId, UpdateClientRequest request)
    {
        var client = await _context.Clients.FindAsync(clientId);
        if (client == null) return null;

        if (request.FirstName != null) client.FirstName = request.FirstName;
        if (request.LastName != null) client.LastName = request.LastName;
        if (request.Address != null) client.Address = request.Address;
        if (request.City != null) client.City = request.City;
        if (request.State != null) client.State = request.State;
        if (request.ZipCode != null) client.ZipCode = request.ZipCode;
        if (request.Phone != null) client.Phone = request.Phone;
        if (request.Email != null) client.Email = request.Email;
        if (request.IsActive.HasValue) client.IsActive = request.IsActive.Value;

        client.ModifiedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return MapToResponse(client);
    }

    public async Task<bool> DeleteClientAsync(int clientId)
    {
        var client = await _context.Clients.FindAsync(clientId);
        if (client == null) return false;

        _context.Clients.Remove(client);
        await _context.SaveChangesAsync();

        return true;
    }

    private static ClientResponse MapToResponse(Client client)
    {
        return new ClientResponse
        {
            ClientId = client.ClientId,
            FirstName = client.FirstName,
            LastName = client.LastName,
            Address = client.Address,
            City = client.City,
            State = client.State,
            ZipCode = client.ZipCode,
            Phone = client.Phone,
            Email = client.Email,
            IsActive = client.IsActive,
            CreatedAt = client.CreatedAt,
            ModifiedAt = client.ModifiedAt
        };
    }
}
