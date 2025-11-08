namespace Scheduling.API.DTOs.Requests;

public class CreateCaregiverRequest
{
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? ZipCode { get; set; }
    public DateTime? HireDate { get; set; }
    public string? CertificationLevel { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateCaregiverRequest
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? ZipCode { get; set; }
    public DateTime? HireDate { get; set; }
    public string? CertificationLevel { get; set; }
    public bool? IsActive { get; set; }
}
