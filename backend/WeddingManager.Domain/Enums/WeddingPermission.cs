namespace WeddingManager.Domain.Enums;

/// <summary>
/// Granular per-wedding capabilities evaluated by authorization policies and UI permission checks.
/// </summary>
public enum WeddingPermission
{
    ViewWedding = 1,
    EditWeddingDetails = 2,
    DeleteWedding = 3,
    ManageTasks = 4,
    DeleteTasks = 5,
    ViewSuppliers = 6,
    ManageSuppliers = 7,
    ViewSupplierDocuments = 8,
    ManageSupplierDocuments = 9,
    UploadImages = 10,
    ManageImages = 11,
    ManageBudget = 12,
    ManageMembers = 13,
    AssignTasks = 14,
    ViewGuests = 15,
    ManageGuests = 16
}
