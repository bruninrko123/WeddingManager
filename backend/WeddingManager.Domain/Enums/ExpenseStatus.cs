namespace WeddingManager.Domain.Enums;
/// <summary>
/// Payment lifecycle states scaffolding the upcoming Budget/Expenses module.
/// </summary>
public enum ExpenseStatus
{
    Pending = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Overdue = 4,
    Cancelled = 5
}