using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Security;

public static class WeddingRolePermissions
{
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
                WeddingPermission.ViewSuppliers,
                WeddingPermission.ManageSuppliers,
                WeddingPermission.ViewSupplierDocuments,
                WeddingPermission.ManageSupplierDocuments,
                WeddingPermission.UploadImages,
                WeddingPermission.ManageImages,
                WeddingPermission.ManageBudget,
                WeddingPermission.ManageMembers
            },
            [WeddingRole.Partner] = new HashSet<WeddingPermission>
            {
                WeddingPermission.ViewWedding,
                WeddingPermission.EditWeddingDetails,
                WeddingPermission.ManageTasks,
                WeddingPermission.DeleteTasks,
                WeddingPermission.ViewSuppliers,
                WeddingPermission.ManageSuppliers,
                WeddingPermission.ViewSupplierDocuments,
                WeddingPermission.ManageSupplierDocuments,
                WeddingPermission.UploadImages,
                WeddingPermission.ManageImages,
                WeddingPermission.ManageBudget,
                WeddingPermission.ManageMembers
            },
            [WeddingRole.Planner] = new HashSet<WeddingPermission>
            {
                WeddingPermission.ViewWedding,
                WeddingPermission.ManageTasks,
                WeddingPermission.DeleteTasks,
                WeddingPermission.ViewSuppliers,
                WeddingPermission.ManageSuppliers,
                WeddingPermission.ViewSupplierDocuments,
                WeddingPermission.ManageSupplierDocuments,
                WeddingPermission.UploadImages,
                WeddingPermission.ManageImages,
                WeddingPermission.ManageBudget
            },
            [WeddingRole.Member] = new HashSet<WeddingPermission>
            {
                WeddingPermission.ViewWedding,
                WeddingPermission.ManageTasks,
                WeddingPermission.ViewSuppliers,
                WeddingPermission.UploadImages
            }
        };

    public static bool HasPermission(WeddingRole role, WeddingPermission permission)
    {
        return RolePermissions.TryGetValue(role, out var permissions) && permissions.Contains(permission);
    }

    public static bool CanManageTargetRole(WeddingRole actorRole, WeddingRole targetRole)
    {
        return actorRole switch
        {
            WeddingRole.Owner => true,
            WeddingRole.Partner => targetRole is WeddingRole.Planner or WeddingRole.Member,
            _ => false
        };
    }
}
