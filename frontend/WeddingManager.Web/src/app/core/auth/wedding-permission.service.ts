import { Injectable } from '@angular/core';
import { WeddingPermission, WeddingRole } from './auth.models';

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

@Injectable({
  providedIn: 'root',
})
export class WeddingPermissionService {
  hasPermission(role: WeddingRole | null | undefined, permission: WeddingPermission): boolean {
    if (!role) return false;
    return ROLE_PERMISSIONS[role]?.has(permission) ?? false;
  }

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

  getAssignableRoles(actorRole: WeddingRole | null | undefined): WeddingRole[] {
    if (actorRole === WeddingRole.Owner) {
      return [WeddingRole.Owner, WeddingRole.Partner, WeddingRole.Planner, WeddingRole.Member];
    }
    if (actorRole === WeddingRole.Partner) {
      return [WeddingRole.Planner, WeddingRole.Member];
    }
    return [];
  }

  getRoleLabel(role: WeddingRole | null | undefined): string {
    if (!role) return '';
    return ROLE_LABELS[role] ?? 'Member';
  }
}
