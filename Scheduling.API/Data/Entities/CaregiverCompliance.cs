namespace Scheduling.API.Data.Entities;

public class CaregiverCompliance
{
    public int ComplianceId { get; set; }
    public int CaregiverId { get; set; }
    public string? RequirementType { get; set; } // License, CPR, Background Check, etc.
    public DateTime? ExpirationDate { get; set; }
    public bool IsCompliant { get; set; } = true;
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedAt { get; set; }

    // Navigation property
    public virtual Caregiver Caregiver { get; set; } = null!;
}
