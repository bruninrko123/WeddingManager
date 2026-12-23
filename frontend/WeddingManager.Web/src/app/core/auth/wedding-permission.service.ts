import { Injectable, inject } from '@angular/core';
import { I18nService } from '../i18n/i18n.service';
import type { TranslationKey } from '../i18n/i18n.types';
import { WeddingPermission, WeddingRole } from './auth.models';

// Mirrors backend WeddingRolePermissions.cs for client-side UI gating; the API remains authoritative.
const ROLE_PERMISSIONS: Record<WeddingRole, ReadonlySet<WeddingPermission>> = {
  [WeddingRole.Owner]: new Set<WeddingPermission>([
    'ViewWedding',
    'EditWeddingDetails',
    'DeleteWedding',
    'ManageTasks',
    'DeleteTasks',
    'AssignTasks',
    'ViewSuppliers',
    'ManageSuppliers',
    'ViewSupplierDocuments',
    'ManageSupplierDocuments',
    'UploadImages',
    'ManageImages',
    'ManageBudget',
    'ManageMembers',
    'ViewGuests',
    'ManageGuests',
  ]),
  [WeddingRole.Partner]: new Set<WeddingPermission>([
    'ViewWedding',
    'EditWeddingDetails',
    'ManageTasks',
    'DeleteTasks',
    'AssignTasks',
    'ViewSuppliers',
    'ManageSuppliers',
    'ViewSupplierDocuments',
    'ManageSupplierDocuments',
    'UploadImages',
    'ManageImages',
    'ManageBudget',
    'ManageMembers',
    'ViewGuests',
    'ManageGuests',
  ]),
  [WeddingRole.Planner]: new Set<WeddingPermission>([
    'ViewWedding',
    'ManageTasks',
    'DeleteTasks',
    'AssignTasks',
    'ViewSuppliers',
    'ManageSuppliers',
    'ViewSupplierDocuments',
    'ManageSupplierDocuments',
    'UploadImages',
    'ManageImages',
    'ManageBudget',
    'ViewGuests',
    'ManageGuests',
  ]),
  [WeddingRole.Member]: new Set<WeddingPermission>([
    'ViewWedding',
    'ManageTasks',
    'ViewSuppliers',
    'UploadImages',
    'ViewGuests',
  ]),
};

const ROLE_LABEL_KEYS: Record<WeddingRole, TranslationKey> = {
  [WeddingRole.Owner]: 'roles.owner',
  [WeddingRole.Partner]: 'roles.partner',
  [WeddingRole.Planner]: 'roles.planner',
  [WeddingRole.Member]: 'roles.member',
};

const ROLE_DESCRIPTION_KEYS: Record<WeddingRole, TranslationKey> = {
  [WeddingRole.Owner]: 'roles.ownerDesc',
  [WeddingRole.Partner]: 'roles.partnerDesc',
  [WeddingRole.Planner]: 'roles.plannerDesc',
  [WeddingRole.Member]: 'roles.memberDesc',
};

/**
 * Evaluates per-wedding role permissions and role-management rules in the UI.
 */
@Injectable({
  providedIn: 'root',
})
export class WeddingPermissionService {
  private readonly i18n = inject(I18nService);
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

  /** Returns the localized display label for a `WeddingRole`. */
  getRoleLabel(role: WeddingRole | null | undefined): string {
    if (!role) return '';
    return this.i18n.t(ROLE_LABEL_KEYS[role] ?? 'roles.member');
  }

  /** Returns a localized summary of what a `WeddingRole` can do. */
  getRoleDescription(role: WeddingRole | null | undefined): string {
    if (!role) return '';
    const key = ROLE_DESCRIPTION_KEYS[role];
    return key ? this.i18n.t(key) : '';
  }
}
