using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Persistence operations for wedding <see cref="Expense"/> and <see cref="ExpenseInstallment"/> records.
/// </summary>
public interface IExpenseRepository
{
    Task<IEnumerable<Expense>> GetByWeddingIdAsync(Guid weddingId);
    Task<Expense?> GetByIdAsync(Guid expenseId, Guid weddingId);
    Task<Expense> AddAsync(Expense expense);
    Task UpdateAsync(Expense expense);
    Task ReplaceInstallmentsAsync(Expense expense, List<ExpenseInstallment> newInstallments);
    Task DeleteAsync(Expense expense);
    Task SaveChangesAsync();
}
