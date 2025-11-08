namespace Scheduling.API.DTOs.Responses;

public class ScheduleCreationResponse
{
    public bool Success { get; set; }
    public ScheduleResponse? Schedule { get; set; }
    public ConflictDetectionResponse? Conflicts { get; set; }
    public string? Message { get; set; }
}
