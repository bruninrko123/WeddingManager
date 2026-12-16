using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Entities;

/// <summary>
/// Wedding expense record with optional supplier link and installment schedule.
/// </summary>
public class Expense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WeddingId { get; set; }
    public Wedding Wedding { get; set; } = null!;

    public Guid? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    public string Title { get; set; } = "";
    public ExpenseType Category { get; set; } = ExpenseType.Other;
    public decimal TotalAmount { get; set; }
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Pending;
    public DateOnly? DueDate { get; set; }
    public DateOnly? PaidDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ExpenseInstallment> Installments { get; set; } = new List<ExpenseInstallment>();

    /// <summary>
    /// Automatically derives the parent expense status from its installment schedule (unless cancelled).
    /// </summary>
    public void RecalculateStatusFromInstallments(DateOnly todayUtc)
    {
        if (Status == ExpenseStatus.Cancelled || Installments.Count == 0)
        {
            return;
        }

        if (Installments.All(i => i.IsPaid))
        {
            Status = ExpenseStatus.Paid;
            PaidDate = Installments
                .Where(i => i.PaidDate.HasValue)
                .Select(i => i.PaidDate!.Value)
                .DefaultIfEmpty(todayUtc)
                .Max();
            return;
        }

        PaidDate = null;

        if (Installments.Any(i => !i.IsPaid && i.DueDate < todayUtc))
        {
            Status = ExpenseStatus.Overdue;
            return;
        }

        Status = Installments.Any(i => i.IsPaid)
            ? ExpenseStatus.PartiallyPaid
            : ExpenseStatus.Pending;
    }
}
