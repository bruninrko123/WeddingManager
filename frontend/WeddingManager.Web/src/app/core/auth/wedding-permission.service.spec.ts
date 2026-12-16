import { TestBed } from '@angular/core/testing';
import { WeddingRole } from './auth.models';
import { WeddingPermissionService } from './wedding-permission.service';

describe('WeddingPermissionService', () => {
  let service: WeddingPermissionService;

  beforeEach(() => {
    TestBed.configureTestingModule({});
    service = TestBed.inject(WeddingPermissionService);
  });

  it('grants Owner all capabilities including DeleteWedding', () => {
    expect(service.hasPermission(WeddingRole.Owner, 'DeleteWedding')).toBe(true);
    expect(service.hasPermission(WeddingRole.Owner, 'ManageMembers')).toBe(true);
    expect(service.hasPermission(WeddingRole.Owner, 'ManageBudget')).toBe(true);
  });

  it('denies Partner DeleteWedding but grants EditWeddingDetails and ManageMembers', () => {
    expect(service.hasPermission(WeddingRole.Partner, 'DeleteWedding')).toBe(false);
    expect(service.hasPermission(WeddingRole.Partner, 'EditWeddingDetails')).toBe(true);
    expect(service.hasPermission(WeddingRole.Partner, 'ManageMembers')).toBe(true);
  });

  it('denies Planner EditWeddingDetails, ManageMembers, and DeleteWedding', () => {
    expect(service.hasPermission(WeddingRole.Planner, 'EditWeddingDetails')).toBe(false);
    expect(service.hasPermission(WeddingRole.Planner, 'ManageMembers')).toBe(false);
    expect(service.hasPermission(WeddingRole.Planner, 'DeleteWedding')).toBe(false);
    expect(service.hasPermission(WeddingRole.Planner, 'ManageSuppliers')).toBe(true);
    expect(service.hasPermission(WeddingRole.Planner, 'ManageBudget')).toBe(true);
  });

  it('restricts Member from DeleteTasks, ManageSuppliers, SupplierDocuments, ManageImages, and ManageBudget', () => {
    expect(service.hasPermission(WeddingRole.Member, 'ViewWedding')).toBe(true);
    expect(service.hasPermission(WeddingRole.Member, 'ManageTasks')).toBe(true);
    expect(service.hasPermission(WeddingRole.Member, 'ViewSuppliers')).toBe(true);
    expect(service.hasPermission(WeddingRole.Member, 'UploadImages')).toBe(true);

    expect(service.hasPermission(WeddingRole.Member, 'DeleteTasks')).toBe(false);
    expect(service.hasPermission(WeddingRole.Member, 'ManageSuppliers')).toBe(false);
    expect(service.hasPermission(WeddingRole.Member, 'ViewSupplierDocuments')).toBe(false);
    expect(service.hasPermission(WeddingRole.Member, 'ManageSupplierDocuments')).toBe(false);
    expect(service.hasPermission(WeddingRole.Member, 'ManageImages')).toBe(false);
    expect(service.hasPermission(WeddingRole.Member, 'ManageBudget')).toBe(false);
  });

  it('enforces role management hierarchy', () => {
    expect(service.canManageTargetRole(WeddingRole.Owner, WeddingRole.Owner)).toBe(true);
    expect(service.canManageTargetRole(WeddingRole.Owner, WeddingRole.Partner)).toBe(true);
    expect(service.canManageTargetRole(WeddingRole.Partner, WeddingRole.Owner)).toBe(false);
    expect(service.canManageTargetRole(WeddingRole.Partner, WeddingRole.Partner)).toBe(false);
    expect(service.canManageTargetRole(WeddingRole.Partner, WeddingRole.Planner)).toBe(true);
    expect(service.canManageTargetRole(WeddingRole.Partner, WeddingRole.Member)).toBe(true);
    expect(service.canManageTargetRole(WeddingRole.Planner, WeddingRole.Member)).toBe(false);
  });

  it('returns plain-English role descriptions for every role', () => {
    expect(service.getRoleDescription(WeddingRole.Owner)).toContain('Full control');
    expect(service.getRoleDescription(WeddingRole.Partner)).toContain('Planners & Members');
    expect(service.getRoleDescription(WeddingRole.Planner)).toContain('suppliers');
    expect(service.getRoleDescription(WeddingRole.Member)).toContain('tasks');
    expect(service.getRoleDescription(null)).toBe('');
  });
});
