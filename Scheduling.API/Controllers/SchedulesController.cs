using Microsoft.AspNetCore.Mvc;
using Scheduling.API.DTOs.Requests;
using Scheduling.API.Services.Interfaces;

namespace Scheduling.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SchedulesController : ControllerBase
{
    private readonly IScheduleService _scheduleService;

    public SchedulesController(IScheduleService scheduleService)
    {
        _scheduleService = scheduleService;
    }

    /// <summary>
    /// Create a new schedule with patterns
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateScheduleRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _scheduleService.CreateScheduleAsync(request);
        
        if (!result.Success)
        {
            // Return 409 Conflict with structured conflict data
            return Conflict(result.Conflicts);
        }

        return CreatedAtAction(nameof(Create), new { id = result.Schedule!.ScheduleId }, result.Schedule);
    }

    /// <summary>
    /// Update an existing schedule (dates only)
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateScheduleRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        try
        {
            var schedule = await _scheduleService.UpdateScheduleAsync(id, request);
            if (schedule == null)
                return NotFound(new { message = $"Schedule with ID {id} not found" });

            return Ok(schedule);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (NotImplementedException ex)
        {
            return StatusCode(501, new { message = ex.Message });
        }
    }

    /// <summary>
    /// Update a schedule pattern (caregiver, times, recurrence)
    /// </summary>
    [HttpPut("patterns/{patternId}")]
    public async Task<IActionResult> UpdatePattern(int patternId, [FromBody] UpdateSchedulePatternRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        try
        {
            var schedule = await _scheduleService.UpdateSchedulePatternAsync(patternId, request);
            if (schedule == null)
                return NotFound(new { message = $"Pattern with ID {patternId} not found" });

            return Ok(schedule);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (NotImplementedException ex)
        {
            return StatusCode(501, new { message = ex.Message });
        }
    }

    /// <summary>
    /// Delete a schedule (removes all patterns)
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _scheduleService.DeleteScheduleAsync(id);
        if (!result)
            return NotFound(new { message = $"Schedule with ID {id} not found" });

        return NoContent();
    }

    /// <summary>
    /// Delete a schedule pattern with scope (this/forward/all)
    /// </summary>
    [HttpDelete("patterns/{patternId}")]
    public async Task<IActionResult> DeletePattern(
        int patternId,
        [FromQuery] UpdateScope scope = UpdateScope.AllOccurrences,
        [FromQuery] DateTime? occurrenceDate = null)
    {
        try
        {
            var result = await _scheduleService.DeleteSchedulePatternAsync(patternId, scope, occurrenceDate);
            if (!result)
                return NotFound(new { message = $"Pattern with ID {patternId} not found" });

            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (NotImplementedException ex)
        {
            return StatusCode(501, new { message = ex.Message });
        }
    }
}
