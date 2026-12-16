using Microsoft.EntityFrameworkCore;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Infraestructure.Repositories;

/// <summary>
/// EF Core repository for wedding expenses and their scheduled installments.
/// </summary>
public class ExpenseRepository : IExpenseRepository
{
    private readonly AppDbContext _context;

    public ExpenseRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Expense>> GetByWeddingIdAsync(Guid weddingId)
    {
        return await _context.Expenses
            .Include(e => e.Supplier)
            .Include(e => e.Installments.OrderBy(i => i.InstallmentNumber))
            .Where(e => e.WeddingId == weddingId)
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync();
    }

    public async Task<Expense?> GetByIdAsync(Guid expenseId, Guid weddingId)
    {
        return await _context.Expenses
            .Include(e => e.Supplier)
            .Include(e => e.Installments.OrderBy(i => i.InstallmentNumber))
            .FirstOrDefaultAsync(e => e.Id == expenseId && e.WeddingId == weddingId);
    }

    public async Task<Expense> AddAsync(Expense expense)
    {
        _context.Expenses.Add(expense);
        await _context.SaveChangesAsync();
        return expense;
    }

    public async Task UpdateAsync(Expense expense)
    {
        await _context.SaveChangesAsync();
    }

    public async Task ReplaceInstallmentsAsync(Expense expense, List<ExpenseInstallment> newInstallments)
    {
        if (expense.Installments.Count > 0)
        {
            _context.ExpenseInstallments.RemoveRange(expense.Installments);
            expense.Installments.Clear();
        }

        if (newInstallments.Count > 0)
        {
            _context.ExpenseInstallments.AddRange(newInstallments);
            foreach (var item in newInstallments)
            {
                expense.Installments.Add(item);
            }
        }

        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(Expense expense)
    {
        _context.Expenses.Remove(expense);
        await _context.SaveChangesAsync();
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}
