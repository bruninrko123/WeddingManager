using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Wedding budget summary and planned budget target endpoints under <c>api/weddings/{weddingId}/budget</c>.
/// </summary>
[Authorize(Policy = WeddingPolicies.ManageBudget)]
[ApiController]
[Route("api/weddings/{weddingId:guid}/budget")]
public class BudgetController : ControllerBase
{
    private readonly BudgetService _budgetService;

    public BudgetController(BudgetService budgetService)
    {
        _budgetService = budgetService;
    }

    [HttpGet]
    public async Task<IActionResult> GetSummary([FromRoute] Guid weddingId)
    {
        try
        {
            var summary = await _budgetService.GetBudgetSummaryAsync(weddingId);
            return Ok(summary);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
    }

    [HttpPut]
    public async Task<IActionResult> UpdatePlannedBudget(
        [FromRoute] Guid weddingId,
        [FromBody] UpdatePlannedBudgetDto dto)
    {
        try
        {
            var summary = await _budgetService.UpdatePlannedBudgetAsync(weddingId, dto);
            return Ok(summary);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
    }
}
