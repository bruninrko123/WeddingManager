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
        var created = await _budgetService.CreateExpenseAsync(weddingId, dto);
        return Ok(created);
    }

    [HttpPut("{expenseId:guid}")]
    public async Task<IActionResult> UpdateExpense(
        [FromRoute] Guid weddingId,
        [FromRoute] Guid expenseId,
        [FromBody] UpdateExpenseDto dto)
    {
        var updated = await _budgetService.UpdateExpenseAsync(weddingId, expenseId, dto);
        return Ok(updated);
    }

    [HttpDelete("{expenseId:guid}")]
    public async Task<IActionResult> DeleteExpense([FromRoute] Guid weddingId, [FromRoute] Guid expenseId)
    {
        await _budgetService.DeleteExpenseAsync(weddingId, expenseId);
        return NoContent();
    }

    [HttpPatch("{expenseId:guid}/installments/{installmentId:guid}/toggle")]
    public async Task<IActionResult> ToggleInstallment(
        [FromRoute] Guid weddingId,
        [FromRoute] Guid expenseId,
        [FromRoute] Guid installmentId,
        [FromBody] ToggleInstallmentDto? dto = null)
    {
        var updated = await _budgetService.ToggleInstallmentAsync(weddingId, expenseId, installmentId, dto);
        return Ok(updated);
    }
}
