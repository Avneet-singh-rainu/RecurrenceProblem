namespace Scheduling.API.Data.Entities;

public class CaregiverClientPreference
{
    public int PreferenceId { get; set; }
    public int CaregiverId { get; set; }
    public int ClientId { get; set; }
    public string PreferenceType { get; set; } = "Neutral"; // Preferred, NotPreferred, Neutral
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual Caregiver Caregiver { get; set; } = null!;
    public virtual Client Client { get; set; } = null!;
    public bool IsActive { get; set; }
}
