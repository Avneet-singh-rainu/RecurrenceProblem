using Microsoft.EntityFrameworkCore;
using Scheduling.API.Data;
using Scheduling.API.Data.Entities;
using Scheduling.API.DTOs.Requests;
using Scheduling.API.DTOs.Responses;
using Scheduling.API.Services.Interfaces;

namespace Scheduling.API.Services.Implementations;

public class CaregiverService : ICaregiverService
{
    private readonly ApplicationDbContext _context;

    public CaregiverService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<CaregiverResponse>> GetAllCaregiversAsync()
    {
        var caregivers = await _context.Caregivers
            .OrderBy(c => c.LastName)
            .ThenBy(c => c.FirstName)
            .ToListAsync();

        return caregivers.Select(MapToResponse);
    }

    public async Task<CaregiverResponse?> GetCaregiverByIdAsync(int caregiverId)
    {
        var caregiver = await _context.Caregivers.FindAsync(caregiverId);
        return caregiver != null ? MapToResponse(caregiver) : null;
    }

    public async Task<IEnumerable<CaregiverResponse>> GetActiveCaregiversAsync()
    {
        var caregivers = await _context.Caregivers
            .Where(c => c.IsActive)
            .OrderBy(c => c.LastName)
            .ThenBy(c => c.FirstName)
            .ToListAsync();

        return caregivers.Select(MapToResponse);
    }

    public async Task<CaregiverResponse> CreateCaregiverAsync(CreateCaregiverRequest request)
    {
        var caregiver = new Caregiver
        {
            FirstName = request.FirstName,
            LastName = request.LastName,
            Phone = request.Phone,
            Email = request.Email,
            Address = request.Address,
            City = request.City,
            State = request.State,
            ZipCode = request.ZipCode,
            HireDate = request.HireDate,
            CertificationLevel = request.CertificationLevel,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _context.Caregivers.Add(caregiver);
        await _context.SaveChangesAsync();

        return MapToResponse(caregiver);
    }

    public async Task<CaregiverResponse?> UpdateCaregiverAsync(int caregiverId, UpdateCaregiverRequest request)
    {
        var caregiver = await _context.Caregivers.FindAsync(caregiverId);
        if (caregiver == null) return null;

        if (request.FirstName != null) caregiver.FirstName = request.FirstName;
        if (request.LastName != null) caregiver.LastName = request.LastName;
        if (request.Phone != null) caregiver.Phone = request.Phone;
        if (request.Email != null) caregiver.Email = request.Email;
        if (request.Address != null) caregiver.Address = request.Address;
        if (request.City != null) caregiver.City = request.City;
        if (request.State != null) caregiver.State = request.State;
        if (request.ZipCode != null) caregiver.ZipCode = request.ZipCode;
        if (request.HireDate.HasValue) caregiver.HireDate = request.HireDate;
        if (request.CertificationLevel != null) caregiver.CertificationLevel = request.CertificationLevel;
        if (request.IsActive.HasValue) caregiver.IsActive = request.IsActive.Value;

        caregiver.ModifiedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return MapToResponse(caregiver);
    }

    public async Task<bool> DeleteCaregiverAsync(int caregiverId)
    {
        var caregiver = await _context.Caregivers.FindAsync(caregiverId);
        if (caregiver == null) return false;

        _context.Caregivers.Remove(caregiver);
        await _context.SaveChangesAsync();

        return true;
    }

    private static CaregiverResponse MapToResponse(Caregiver caregiver)
    {
        return new CaregiverResponse
        {
            CaregiverId = caregiver.CaregiverId,
            FirstName = caregiver.FirstName,
            LastName = caregiver.LastName,
            Phone = caregiver.Phone,
            Email = caregiver.Email,
            Address = caregiver.Address,
            City = caregiver.City,
            State = caregiver.State,
            ZipCode = caregiver.ZipCode,
            HireDate = caregiver.HireDate,
            CertificationLevel = caregiver.CertificationLevel,
            IsActive = caregiver.IsActive,
            CreatedAt = caregiver.CreatedAt,
            ModifiedAt = caregiver.ModifiedAt
        };
    }
}
