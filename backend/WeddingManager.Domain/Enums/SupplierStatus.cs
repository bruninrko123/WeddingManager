namespace WeddingManager.Domain.Enums;

/// <summary>
/// Pipeline stages tracking a supplier from initial research to booking.
/// </summary>
public enum SupplierStatus
{
    Researching = 1,
    Quoted = 2,
    Booked = 3
}
