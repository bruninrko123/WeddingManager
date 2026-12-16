namespace WeddingManager.Domain.Entities;

/// <summary>
/// Individual scheduled payment installment belonging to an <see cref="Expense"/>.
/// </summary>
public class ExpenseInstallment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExpenseId { get; set; }
    public Expense Expense { get; set; } = null!;

    public int InstallmentNumber { get; set; }
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public bool IsPaid { get; set; }
    public DateOnly? PaidDate { get; set; }
    public string? Notes { get; set; }
}
