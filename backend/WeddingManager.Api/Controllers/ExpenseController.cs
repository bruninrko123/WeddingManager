using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Wedding expense and installment schedule endpoints under <c>api/weddings/{weddingId}/expenses</c>.
/// </summary>
[Authorize(Policy = WeddingPolicies.ManageBudget)]
[ApiController]
[Route("api/weddings/{weddingId:guid}/expenses")]
public class ExpenseController : ControllerBase
{
    private readonly BudgetService _budgetService;

    public ExpenseController(BudgetService budgetService)
    {
        _budgetService = budgetService;
    }

    [HttpPost]
    public async Task<IActionResult> CreateExpense(
        [FromRoute] Guid weddingId,
        [FromBody] CreateExpenseDto dto)
    {
        try
        {
            var created = await _budgetService.CreateExpenseAsync(weddingId, dto);
            return Ok(created);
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

    [HttpPut("{expenseId:guid}")]
    public async Task<IActionResult> UpdateExpense(
        [FromRoute] Guid weddingId,
        [FromRoute] Guid expenseId,
        [FromBody] UpdateExpenseDto dto)
    {
        try
        {
            var updated = await _budgetService.UpdateExpenseAsync(weddingId, expenseId, dto);
            return Ok(updated);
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

    [HttpDelete("{expenseId:guid}")]
    public async Task<IActionResult> DeleteExpense([FromRoute] Guid weddingId, [FromRoute] Guid expenseId)
    {
        try
        {
            await _budgetService.DeleteExpenseAsync(weddingId, expenseId);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
    }

    [HttpPatch("{expenseId:guid}/installments/{installmentId:guid}/toggle")]
    public async Task<IActionResult> ToggleInstallment(
        [FromRoute] Guid weddingId,
        [FromRoute] Guid expenseId,
        [FromRoute] Guid installmentId,
        [FromBody] ToggleInstallmentDto? dto = null)
    {
        try
        {
            var updated = await _budgetService.ToggleInstallmentAsync(weddingId, expenseId, installmentId, dto);
            return Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
    }
}
