namespace Scheduling.API.Data.Entities;

public class Caregiver
{
    public int CaregiverId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? ZipCode { get; set; }
    public DateTime? HireDate { get; set; }
    public string? CertificationLevel { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedAt { get; set; }

    // Navigation properties
    public virtual ICollection<SchedulePattern> SchedulePatterns { get; set; } = new List<SchedulePattern>();
    public virtual ICollection<CaregiverConstraints> Constraints { get; set; } = new List<CaregiverConstraints>();
    public virtual ICollection<CaregiverUnavailability> Unavailabilities { get; set; } = new List<CaregiverUnavailability>();
    public virtual ICollection<CaregiverAvailability> Availabilities { get; set; } = new List<CaregiverAvailability>();
    public virtual ICollection<CaregiverCompliance> Compliances { get; set; } = new List<CaregiverCompliance>();
    public virtual ICollection<CaregiverClientPreference> Preferences { get; set; } = new List<CaregiverClientPreference>();
}
