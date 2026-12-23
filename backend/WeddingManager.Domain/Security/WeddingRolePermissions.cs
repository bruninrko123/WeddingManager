using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Security;

/// <summary>
/// Central 4-role permission matrix and role-management hierarchy for weddings.
/// </summary>
public static class WeddingRolePermissions
{
    // Role tiers from highest to lowest privilege: Owner > Partner > Planner > Member.
    private static readonly IReadOnlyDictionary<WeddingRole, IReadOnlySet<WeddingPermission>> RolePermissions =
        new Dictionary<WeddingRole, IReadOnlySet<WeddingPermission>>
        {
            [WeddingRole.Owner] = new HashSet<WeddingPermission>
            {
                WeddingPermission.ViewWedding,
                WeddingPermission.EditWeddingDetails,
                WeddingPermission.DeleteWedding,
                WeddingPermission.ManageTasks,
                WeddingPermission.DeleteTasks,
                WeddingPermission.AssignTasks,
                WeddingPermission.ViewSuppliers,
                WeddingPermission.ManageSuppliers,
                WeddingPermission.ViewSupplierDocuments,
                WeddingPermission.ManageSupplierDocuments,
                WeddingPermission.UploadImages,
                WeddingPermission.ManageImages,
                WeddingPermission.ManageBudget,
                WeddingPermission.ManageMembers,
                WeddingPermission.ViewGuests,
                WeddingPermission.ManageGuests
            },
            [WeddingRole.Partner] = new HashSet<WeddingPermission>
            {
                WeddingPermission.ViewWedding,
                WeddingPermission.EditWeddingDetails,
                WeddingPermission.ManageTasks,
                WeddingPermission.DeleteTasks,
                WeddingPermission.AssignTasks,
                WeddingPermission.ViewSuppliers,
                WeddingPermission.ManageSuppliers,
                WeddingPermission.ViewSupplierDocuments,
                WeddingPermission.ManageSupplierDocuments,
                WeddingPermission.UploadImages,
                WeddingPermission.ManageImages,
                WeddingPermission.ManageBudget,
                WeddingPermission.ManageMembers,
                WeddingPermission.ViewGuests,
                WeddingPermission.ManageGuests
            },
            [WeddingRole.Planner] = new HashSet<WeddingPermission>
            {
                WeddingPermission.ViewWedding,
                WeddingPermission.ManageTasks,
                WeddingPermission.DeleteTasks,
                WeddingPermission.AssignTasks,
                WeddingPermission.ViewSuppliers,
                WeddingPermission.ManageSuppliers,
                WeddingPermission.ViewSupplierDocuments,
                WeddingPermission.ManageSupplierDocuments,
                WeddingPermission.UploadImages,
                WeddingPermission.ManageImages,
                WeddingPermission.ManageBudget,
                WeddingPermission.ViewGuests,
                WeddingPermission.ManageGuests
            },
            // Members can collaborate on tasks, view suppliers, upload photos, and view guests (read-only),
            // but cannot view confidential supplier documents, delete tasks, access the budget, or manage guests.
            [WeddingRole.Member] = new HashSet<WeddingPermission>
            {
                WeddingPermission.ViewWedding,
                WeddingPermission.ManageTasks,
                WeddingPermission.ViewSuppliers,
                WeddingPermission.UploadImages,
                WeddingPermission.ViewGuests
            }
        };

    /// <summary>
    /// Returns true if <paramref name="role"/> grants <paramref name="permission"/>.
    /// </summary>
    public static bool HasPermission(WeddingRole role, WeddingPermission permission)
    {
        return RolePermissions.TryGetValue(role, out var permissions) && permissions.Contains(permission);
    }

    /// <summary>
    /// Determines whether an actor with <paramref name="actorRole"/> may assign, change, or remove <paramref name="targetRole"/>.
    /// </summary>
    public static bool CanManageTargetRole(WeddingRole actorRole, WeddingRole targetRole)
    {
        return actorRole switch
        {
            WeddingRole.Owner => true,
            // Partners cannot promote to or modify Owners/Partners; they only manage Planners and Members.
            WeddingRole.Partner => targetRole is WeddingRole.Planner or WeddingRole.Member,
            _ => false
        };
    }
}
