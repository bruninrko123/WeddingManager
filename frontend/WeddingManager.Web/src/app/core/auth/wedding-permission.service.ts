import { Injectable } from '@angular/core';
import { WeddingPermission, WeddingRole } from './auth.models';

// Mirrors backend WeddingRolePermissions.cs for client-side UI gating; the API remains authoritative.
const ROLE_PERMISSIONS: Record<WeddingRole, ReadonlySet<WeddingPermission>> = {
  [WeddingRole.Owner]: new Set<WeddingPermission>([
    'ViewWedding',
    'EditWeddingDetails',
    'DeleteWedding',
    'ManageTasks',
    'DeleteTasks',
    'ViewSuppliers',
    'ManageSuppliers',
    'ViewSupplierDocuments',
    'ManageSupplierDocuments',
    'UploadImages',
    'ManageImages',
    'ManageBudget',
    'ManageMembers',
  ]),
  [WeddingRole.Partner]: new Set<WeddingPermission>([
    'ViewWedding',
    'EditWeddingDetails',
    'ManageTasks',
    'DeleteTasks',
    'ViewSuppliers',
    'ManageSuppliers',
    'ViewSupplierDocuments',
    'ManageSupplierDocuments',
    'UploadImages',
    'ManageImages',
    'ManageBudget',
    'ManageMembers',
  ]),
  [WeddingRole.Planner]: new Set<WeddingPermission>([
    'ViewWedding',
    'ManageTasks',
    'DeleteTasks',
    'ViewSuppliers',
    'ManageSuppliers',
    'ViewSupplierDocuments',
    'ManageSupplierDocuments',
    'UploadImages',
    'ManageImages',
    'ManageBudget',
  ]),
  [WeddingRole.Member]: new Set<WeddingPermission>([
    'ViewWedding',
    'ManageTasks',
    'ViewSuppliers',
    'UploadImages',
  ]),
};

const ROLE_LABELS: Record<WeddingRole, string> = {
  [WeddingRole.Owner]: 'Owner',
  [WeddingRole.Partner]: 'Partner',
  [WeddingRole.Planner]: 'Planner',
  [WeddingRole.Member]: 'Member',
};

/**
 * Evaluates per-wedding role permissions and role-management rules in the UI.
 */
@Injectable({
  providedIn: 'root',
})
export class WeddingPermissionService {
  /** Returns true if `role` includes the given `permission`. */
  hasPermission(role: WeddingRole | null | undefined, permission: WeddingPermission): boolean {
    if (!role) return false;
    return ROLE_PERMISSIONS[role]?.has(permission) ?? false;
  }

  /** Returns true if `actorRole` may assign, edit, or remove a member with `targetRole`. */
  canManageTargetRole(
    actorRole: WeddingRole | null | undefined,
    targetRole: WeddingRole,
  ): boolean {
    if (actorRole === WeddingRole.Owner) return true;
    if (actorRole === WeddingRole.Partner) {
      return targetRole === WeddingRole.Planner || targetRole === WeddingRole.Member;
    }
    return false;
  }

  /** Lists the roles `actorRole` is allowed to assign when inviting or editing members. */
  getAssignableRoles(actorRole: WeddingRole | null | undefined): WeddingRole[] {
    if (actorRole === WeddingRole.Owner) {
      return [WeddingRole.Owner, WeddingRole.Partner, WeddingRole.Planner, WeddingRole.Member];
    }
    if (actorRole === WeddingRole.Partner) {
      return [WeddingRole.Planner, WeddingRole.Member];
    }
    return [];
  }

  /** Returns the human-readable display label for a `WeddingRole`. */
  getRoleLabel(role: WeddingRole | null | undefined): string {
    if (!role) return '';
    return ROLE_LABELS[role] ?? 'Member';
  }
}
