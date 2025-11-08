namespace Scheduling.API.Data.Entities;

public class ClientAuthorization
{
    public int AuthorizationId { get; set; }
    public int ClientId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public decimal AuthorizedHours { get; set; }
    public string? AuthorizationNumber { get; set; }
    public string? InsuranceProvider { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedAt { get; set; }

    // Navigation property
    public virtual Client Client { get; set; } = null!;
}
