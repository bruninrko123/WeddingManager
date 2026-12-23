using WeddingManager.Domain.Enums;

namespace WeddingManager.Api.Authorization;

/// <summary>
/// Policy name constants matching <see cref="WeddingPermission"/> enum names for <c>[Authorize(Policy = ...)]</c>.
/// </summary>
public static class WeddingPolicies
{
    public const string ViewWedding = nameof(WeddingPermission.ViewWedding);
    public const string EditWeddingDetails = nameof(WeddingPermission.EditWeddingDetails);
    public const string DeleteWedding = nameof(WeddingPermission.DeleteWedding);
    public const string ManageTasks = nameof(WeddingPermission.ManageTasks);
    public const string DeleteTasks = nameof(WeddingPermission.DeleteTasks);
    public const string ViewSuppliers = nameof(WeddingPermission.ViewSuppliers);
    public const string ManageSuppliers = nameof(WeddingPermission.ManageSuppliers);
    public const string ViewSupplierDocuments = nameof(WeddingPermission.ViewSupplierDocuments);
    public const string ManageSupplierDocuments = nameof(WeddingPermission.ManageSupplierDocuments);
    public const string UploadImages = nameof(WeddingPermission.UploadImages);
    public const string ManageImages = nameof(WeddingPermission.ManageImages);
    public const string ManageBudget = nameof(WeddingPermission.ManageBudget);
    public const string ManageMembers = nameof(WeddingPermission.ManageMembers);
    public const string AssignTasks = nameof(WeddingPermission.AssignTasks);
    public const string ViewGuests = nameof(WeddingPermission.ViewGuests);
    public const string ManageGuests = nameof(WeddingPermission.ManageGuests);
}
