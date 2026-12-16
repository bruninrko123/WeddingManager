using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.DTOs;

public class UpdatePlannedBudgetDto
{
    public decimal? PlannedBudget { get; set; }
}

public class ExpenseInstallmentInputDto
{
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public bool IsPaid { get; set; }
    public DateOnly? PaidDate { get; set; }
    public string? Notes { get; set; }
}

public class CreateExpenseDto
{
    public string Title { get; set; } = "";
    public ExpenseType Category { get; set; } = ExpenseType.Other;
    public decimal TotalAmount { get; set; }
    public Guid? SupplierId { get; set; }
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Pending;
    public DateOnly? DueDate { get; set; }
    public DateOnly? PaidDate { get; set; }
    public string? Notes { get; set; }
    public int? AutoSplitCount { get; set; }
    public DateOnly? FirstInstallmentDueDate { get; set; }
    public List<ExpenseInstallmentInputDto>? Installments { get; set; }
}

public class UpdateExpenseDto
{
    public string Title { get; set; } = "";
    public ExpenseType Category { get; set; } = ExpenseType.Other;
    public decimal TotalAmount { get; set; }
    public Guid? SupplierId { get; set; }
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Pending;
    public DateOnly? DueDate { get; set; }
    public DateOnly? PaidDate { get; set; }
    public string? Notes { get; set; }
    public int? AutoSplitCount { get; set; }
    public DateOnly? FirstInstallmentDueDate { get; set; }
    public List<ExpenseInstallmentInputDto>? Installments { get; set; }
}

public class ToggleInstallmentDto
{
    public bool? IsPaid { get; set; }
    public DateOnly? PaidDate { get; set; }
}

public class ExpenseInstallmentDto
{
    public Guid Id { get; set; }
    public Guid ExpenseId { get; set; }
    public int InstallmentNumber { get; set; }
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public bool IsPaid { get; set; }
    public DateOnly? PaidDate { get; set; }
    public bool IsOverdue { get; set; }
    public string? Notes { get; set; }
}

public class ExpenseDto
{
    public Guid Id { get; set; }
    public Guid WeddingId { get; set; }
    public Guid? SupplierId { get; set; }
    public string? SupplierName { get; set; }
    public string Title { get; set; } = "";
    public ExpenseType Category { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public ExpenseStatus Status { get; set; }
    public DateOnly? DueDate { get; set; }
    public DateOnly? PaidDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<ExpenseInstallmentDto> Installments { get; set; } = new();
}

public class UpcomingInstallmentDto
{
    public Guid Id { get; set; }
    public Guid ExpenseId { get; set; }
    public string ExpenseTitle { get; set; } = "";
    public ExpenseType Category { get; set; }
    public string? SupplierName { get; set; }
    public int InstallmentNumber { get; set; }
    public int TotalInstallments { get; set; }
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public bool IsOverdue { get; set; }
}

public class BudgetSummaryDto
{
    public decimal? PlannedBudget { get; set; }
    public decimal TotalCommitted { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal TotalRemainingToPay { get; set; }
    public decimal? RemainingBudget { get; set; }
    public decimal PercentageUsed { get; set; }
    public int OverdueInstallmentCount { get; set; }
    public List<ExpenseDto> Expenses { get; set; } = new();
    public List<UpcomingInstallmentDto> UpcomingInstallments { get; set; } = new();
}
