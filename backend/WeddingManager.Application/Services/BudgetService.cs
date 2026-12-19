using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.Services;

/// <summary>
/// Manages wedding planned budget, expenses, auto-split installments, and live financial totals.
/// </summary>
public class BudgetService
{
    private readonly IWeddingRepository _weddingRepository;
    private readonly IExpenseRepository _expenseRepository;
    private readonly ISupplierRepository _supplierRepository;
    private readonly IRequestDiagnostics _diagnostics;

    public BudgetService(
        IWeddingRepository weddingRepository,
        IExpenseRepository expenseRepository,
        ISupplierRepository supplierRepository,
        IRequestDiagnostics diagnostics)
    {
        _weddingRepository = weddingRepository;
        _expenseRepository = expenseRepository;
        _supplierRepository = supplierRepository;
        _diagnostics = diagnostics;
    }

    public async Task<BudgetSummaryDto> GetBudgetSummaryAsync(Guid weddingId)
    {
        var wedding = await _weddingRepository.GetByIdAsync(weddingId)
            ?? throw new NotFoundException("Wedding not found.");

        var expenses = (await _expenseRepository.GetByWeddingIdAsync(weddingId)).ToList();
        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);

        var expenseDtos = expenses.Select(e => MapExpenseDto(e, todayUtc)).ToList();
        var activeExpenses = expenses.Where(e => e.Status != ExpenseStatus.Cancelled).ToList();

        var totalCommitted = Math.Round(activeExpenses.Sum(e => e.TotalAmount), 2);
        var totalPaid = Math.Round(activeExpenses.Sum(CalculatePaidAmount), 2);
        var totalRemainingToPay = Math.Max(0m, Math.Round(totalCommitted - totalPaid, 2));

        decimal? remainingBudget = wedding.PlannedBudget.HasValue
            ? Math.Round(wedding.PlannedBudget.Value - totalCommitted, 2)
            : null;

        var percentageUsed = wedding.PlannedBudget.HasValue && wedding.PlannedBudget.Value > 0m
            ? Math.Round((totalCommitted / wedding.PlannedBudget.Value) * 100m, 1)
            : 0m;

        var upcomingInstallments = activeExpenses
            .SelectMany(e => e.Installments
                .Where(i => !i.IsPaid)
                .Select(i => new UpcomingInstallmentDto
                {
                    Id = i.Id,
                    ExpenseId = e.Id,
                    ExpenseTitle = e.Title,
                    Category = e.Category,
                    SupplierName = e.Supplier?.Name,
                    InstallmentNumber = i.InstallmentNumber,
                    TotalInstallments = e.Installments.Count,
                    Amount = i.Amount,
                    DueDate = i.DueDate,
                    IsOverdue = i.DueDate < todayUtc
                }))
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.InstallmentNumber)
            .ToList();

        return new BudgetSummaryDto
        {
            PlannedBudget = wedding.PlannedBudget,
            TotalCommitted = totalCommitted,
            TotalPaid = totalPaid,
            TotalRemainingToPay = totalRemainingToPay,
            RemainingBudget = remainingBudget,
            PercentageUsed = percentageUsed,
            OverdueInstallmentCount = upcomingInstallments.Count(i => i.IsOverdue),
            Expenses = expenseDtos,
            UpcomingInstallments = upcomingInstallments
        };
    }

    public async Task<BudgetSummaryDto> UpdatePlannedBudgetAsync(Guid weddingId, UpdatePlannedBudgetDto dto)
    {
        if (dto.PlannedBudget.HasValue && dto.PlannedBudget.Value < 0m)
        {
            throw new ValidationException("Planned budget cannot be negative.");
        }

        var wedding = await _weddingRepository.GetByIdAsync(weddingId)
            ?? throw new NotFoundException("Wedding not found.");

        wedding.PlannedBudget = dto.PlannedBudget.HasValue
            ? Math.Round(dto.PlannedBudget.Value, 2)
            : null;

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Updating planned budget in PostgreSQL.",
            new { entity = "Wedding", entityId = weddingId, operation = "UpdatePlannedBudget", changedFields = new[] { nameof(Wedding.PlannedBudget) }, transactionStatus = "Pending" });

        try
        {
            await _weddingRepository.UpdateAsync(wedding);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Planned budget update committed.",
                new { entity = "Wedding", entityId = weddingId, operation = "UpdatePlannedBudget", transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to update planned budget in PostgreSQL.",
                new { entity = "Wedding", entityId = weddingId, operation = "UpdatePlannedBudget", transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }

        return await GetBudgetSummaryAsync(weddingId);
    }

    public async Task<ExpenseDto> CreateExpenseAsync(Guid weddingId, CreateExpenseDto dto)
    {
        var wedding = await _weddingRepository.GetByIdAsync(weddingId)
            ?? throw new NotFoundException("Wedding not found.");

        var normalizedTitle = ValidateExpenseFields(dto.Title, dto.TotalAmount, dto.Notes);
        var supplier = await ResolveSupplierAsync(weddingId, dto.SupplierId);

        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        var expenseId = Guid.NewGuid();

        var installments = BuildInstallments(
            expenseId,
            dto.TotalAmount,
            dto.Installments,
            dto.AutoSplitCount,
            dto.FirstInstallmentDueDate ?? dto.DueDate ?? todayUtc);

        var expense = new Expense
        {
            Id = expenseId,
            WeddingId = wedding.Id,
            SupplierId = supplier?.Id,
            Supplier = supplier,
            Title = normalizedTitle,
            Category = Enum.IsDefined(dto.Category) ? dto.Category : ExpenseType.Other,
            TotalAmount = Math.Round(dto.TotalAmount, 2),
            Status = Enum.IsDefined(dto.Status) ? dto.Status : ExpenseStatus.Pending,
            DueDate = installments.Count > 0 ? installments.First().DueDate : dto.DueDate,
            PaidDate = dto.PaidDate,
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            CreatedAt = DateTime.UtcNow,
            Installments = installments
        };

        ApplyStatusRules(expense, todayUtc);
        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Creating expense and installment schedule in PostgreSQL.",
            new { entity = "Expense", entityId = expense.Id, weddingId, installmentCount = installments.Count, transactionStatus = "Pending" });

        try
        {
            await _expenseRepository.AddAsync(expense);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Expense and installment schedule committed.",
                new { entity = "Expense", entityId = expense.Id, weddingId, installmentCount = installments.Count, transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to create expense in PostgreSQL.",
                new { entity = "Expense", entityId = expense.Id, weddingId, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }

        return MapExpenseDto(expense, todayUtc);
    }

    public async Task<ExpenseDto> UpdateExpenseAsync(Guid weddingId, Guid expenseId, UpdateExpenseDto dto)
    {
        var expense = await _expenseRepository.GetByIdAsync(expenseId, weddingId)
            ?? throw new NotFoundException("Expense not found.");

        var normalizedTitle = ValidateExpenseFields(dto.Title, dto.TotalAmount, dto.Notes);
        var supplier = await ResolveSupplierAsync(weddingId, dto.SupplierId);
        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);

        var newInstallments = BuildInstallments(
            expense.Id,
            dto.TotalAmount,
            dto.Installments,
            dto.AutoSplitCount,
            dto.FirstInstallmentDueDate ?? dto.DueDate ?? todayUtc);

        expense.SupplierId = supplier?.Id;
        expense.Supplier = supplier;
        expense.Title = normalizedTitle;
        expense.Category = Enum.IsDefined(dto.Category) ? dto.Category : ExpenseType.Other;
        expense.TotalAmount = Math.Round(dto.TotalAmount, 2);
        expense.Status = Enum.IsDefined(dto.Status) ? dto.Status : ExpenseStatus.Pending;
        expense.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
        expense.DueDate = newInstallments.Count > 0 ? newInstallments.First().DueDate : dto.DueDate;
        expense.PaidDate = dto.PaidDate;

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Updating expense and replacing installments in PostgreSQL.",
            new { entity = "Expense", entityId = expense.Id, weddingId, installmentCount = newInstallments.Count, transactionStatus = "Pending" });

        try
        {
            await _expenseRepository.ReplaceInstallmentsAsync(expense, newInstallments);
            ApplyStatusRules(expense, todayUtc);
            await _expenseRepository.SaveChangesAsync();
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Expense update committed.",
                new { entity = "Expense", entityId = expense.Id, weddingId, installmentCount = newInstallments.Count, transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to update expense in PostgreSQL.",
                new { entity = "Expense", entityId = expense.Id, weddingId, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }

        return MapExpenseDto(expense, todayUtc);
    }

    public async Task DeleteExpenseAsync(Guid weddingId, Guid expenseId)
    {
        var expense = await _expenseRepository.GetByIdAsync(expenseId, weddingId)
            ?? throw new NotFoundException("Expense not found.");

        _diagnostics.Record(
            "DatabaseDeleteStarted",
            "Deleting expense from PostgreSQL.",
            new { entity = "Expense", entityId = expenseId, weddingId, transactionStatus = "Pending" });

        try
        {
            await _expenseRepository.DeleteAsync(expense);
            _diagnostics.Record(
                "DatabaseDeleteCompleted",
                "Expense deleted from PostgreSQL.",
                new { entity = "Expense", entityId = expenseId, weddingId, transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseDeleteFailed",
                "Failed to delete expense from PostgreSQL.",
                new { entity = "Expense", entityId = expenseId, weddingId, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }
    }

    public async Task<ExpenseDto> ToggleInstallmentAsync(
        Guid weddingId,
        Guid expenseId,
        Guid installmentId,
        ToggleInstallmentDto? dto)
    {
        var expense = await _expenseRepository.GetByIdAsync(expenseId, weddingId)
            ?? throw new NotFoundException("Expense not found.");

        if (expense.Status == ExpenseStatus.Cancelled)
        {
            throw new ConflictException("Cannot update installments on a cancelled expense.");
        }

        var installment = expense.Installments.FirstOrDefault(i => i.Id == installmentId)
            ?? throw new NotFoundException("Installment not found.");

        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        var nextPaid = dto?.IsPaid ?? !installment.IsPaid;

        installment.IsPaid = nextPaid;
        installment.PaidDate = nextPaid ? (dto?.PaidDate ?? todayUtc) : null;

        expense.RecalculateStatusFromInstallments(todayUtc);

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Toggling expense installment status in PostgreSQL.",
            new { entity = "ExpenseInstallment", entityId = installmentId, expenseId, weddingId, isPaid = nextPaid, expenseStatus = expense.Status.ToString(), transactionStatus = "Pending" });

        try
        {
            await _expenseRepository.SaveChangesAsync();
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Expense installment toggle committed.",
                new { entity = "ExpenseInstallment", entityId = installmentId, expenseId, weddingId, expenseStatus = expense.Status.ToString(), transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to persist expense installment toggle.",
                new { entity = "ExpenseInstallment", entityId = installmentId, expenseId, weddingId, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }

        return MapExpenseDto(expense, todayUtc);
    }

    private async Task<Supplier?> ResolveSupplierAsync(Guid weddingId, Guid? supplierId)
    {
        if (!supplierId.HasValue || supplierId.Value == Guid.Empty)
        {
            return null;
        }

        var supplier = await _supplierRepository.GetByIdAsync(supplierId.Value, weddingId, includeArchived: true)
            ?? throw new ValidationException("Selected supplier was not found in this wedding.");

        return supplier;
    }

    private static string ValidateExpenseFields(string title, decimal totalAmount, string? notes)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ValidationException("Expense title is required.");
        }

        var trimmedTitle = title.Trim();
        if (trimmedTitle.Length > 150)
        {
            throw new ValidationException("Expense title must be 150 characters or fewer.");
        }

        if (totalAmount <= 0m)
        {
            throw new ValidationException("Expense amount must be greater than zero.");
        }

        if (!string.IsNullOrWhiteSpace(notes) && notes.Trim().Length > 500)
        {
            throw new ValidationException("Expense notes must be 500 characters or fewer.");
        }

        return trimmedTitle;
    }

    private static List<ExpenseInstallment> BuildInstallments(
        Guid expenseId,
        decimal totalAmount,
        List<ExpenseInstallmentInputDto>? customInstallments,
        int? autoSplitCount,
        DateOnly firstDueDate)
    {
        var roundedTotal = Math.Round(totalAmount, 2);

        if (customInstallments != null && customInstallments.Count > 0)
        {
            if (customInstallments.Any(i => i.Amount <= 0m))
            {
                throw new ValidationException("Every installment amount must be greater than zero.");
            }

            var sum = Math.Round(customInstallments.Sum(i => Math.Round(i.Amount, 2)), 2);
            if (Math.Abs(sum - roundedTotal) > 0.01m)
            {
                throw new ValidationException("Installment amounts must add up to the total expense amount.");
            }

            var ordered = customInstallments.OrderBy(i => i.DueDate).ToList();
            return ordered
                .Select((item, idx) => new ExpenseInstallment
                {
                    Id = Guid.NewGuid(),
                    ExpenseId = expenseId,
                    InstallmentNumber = idx + 1,
                    Amount = Math.Round(item.Amount, 2),
                    DueDate = item.DueDate,
                    IsPaid = item.IsPaid,
                    PaidDate = item.IsPaid ? (item.PaidDate ?? DateOnly.FromDateTime(DateTime.UtcNow)) : null,
                    Notes = string.IsNullOrWhiteSpace(item.Notes) ? null : item.Notes.Trim()
                })
                .ToList();
        }

        if (autoSplitCount.HasValue && autoSplitCount.Value > 1)
        {
            if (autoSplitCount.Value > 48)
            {
                throw new ValidationException("An expense can be split into at most 48 installments.");
            }

            var count = autoSplitCount.Value;
            var baseAmount = Math.Floor((roundedTotal / count) * 100m) / 100m;
            var remainder = roundedTotal - (baseAmount * count);
            var list = new List<ExpenseInstallment>(count);

            for (var i = 0; i < count; i++)
            {
                var amount = i == count - 1 ? Math.Round(baseAmount + remainder, 2) : baseAmount;
                list.Add(new ExpenseInstallment
                {
                    Id = Guid.NewGuid(),
                    ExpenseId = expenseId,
                    InstallmentNumber = i + 1,
                    Amount = amount,
                    DueDate = firstDueDate.AddMonths(i),
                    IsPaid = false
                });
            }

            return list;
        }

        return new List<ExpenseInstallment>();
    }

    private static void ApplyStatusRules(Expense expense, DateOnly todayUtc)
    {
        if (expense.Status == ExpenseStatus.Cancelled)
        {
            return;
        }

        if (expense.Installments.Count > 0)
        {
            expense.RecalculateStatusFromInstallments(todayUtc);
            return;
        }

        if (expense.Status == ExpenseStatus.Paid)
        {
            expense.PaidDate ??= todayUtc;
        }
        else
        {
            expense.PaidDate = null;
            if (expense.Status == ExpenseStatus.Pending && expense.DueDate.HasValue && expense.DueDate.Value < todayUtc)
            {
                expense.Status = ExpenseStatus.Overdue;
            }
        }
    }

    private static decimal CalculatePaidAmount(Expense expense)
    {
        if (expense.Status == ExpenseStatus.Cancelled)
        {
            return 0m;
        }

        if (expense.Installments.Count > 0)
        {
            return expense.Installments.Where(i => i.IsPaid).Sum(i => i.Amount);
        }

        return expense.Status == ExpenseStatus.Paid ? expense.TotalAmount : 0m;
    }

    private static ExpenseDto MapExpenseDto(Expense expense, DateOnly todayUtc)
    {
        var effectiveStatus = expense.Status;
        if (effectiveStatus != ExpenseStatus.Cancelled && expense.Installments.Count > 0)
        {
            if (expense.Installments.All(i => i.IsPaid))
            {
                effectiveStatus = ExpenseStatus.Paid;
            }
            else if (expense.Installments.Any(i => !i.IsPaid && i.DueDate < todayUtc))
            {
                effectiveStatus = ExpenseStatus.Overdue;
            }
            else if (expense.Installments.Any(i => i.IsPaid))
            {
                effectiveStatus = ExpenseStatus.PartiallyPaid;
            }
            else
            {
                effectiveStatus = ExpenseStatus.Pending;
            }
        }
        else if (effectiveStatus == ExpenseStatus.Pending && expense.DueDate.HasValue && expense.DueDate.Value < todayUtc)
        {
            effectiveStatus = ExpenseStatus.Overdue;
        }

        return new ExpenseDto
        {
            Id = expense.Id,
            WeddingId = expense.WeddingId,
            SupplierId = expense.SupplierId,
            SupplierName = expense.Supplier?.Name,
            Title = expense.Title,
            Category = expense.Category,
            TotalAmount = expense.TotalAmount,
            PaidAmount = Math.Round(CalculatePaidAmount(expense), 2),
            Status = effectiveStatus,
            DueDate = expense.DueDate,
            PaidDate = expense.PaidDate,
            Notes = expense.Notes,
            CreatedAt = expense.CreatedAt,
            Installments = expense.Installments
                .OrderBy(i => i.InstallmentNumber)
                .Select(i => new ExpenseInstallmentDto
                {
                    Id = i.Id,
                    ExpenseId = i.ExpenseId,
                    InstallmentNumber = i.InstallmentNumber,
                    Amount = i.Amount,
                    DueDate = i.DueDate,
                    IsPaid = i.IsPaid,
                    PaidDate = i.PaidDate,
                    IsOverdue = !i.IsPaid && i.DueDate < todayUtc && effectiveStatus != ExpenseStatus.Cancelled,
                    Notes = i.Notes
                })
                .ToList()
        };
    }
}
