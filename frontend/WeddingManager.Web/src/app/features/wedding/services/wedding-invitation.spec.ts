import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { WeddingRole } from '../../../core/auth/auth.models';
import { environment } from '../../../../environments/environment';
import { WeddingInvitationService } from './wedding-invitation';

describe('WeddingInvitationService', () => {
  let service: WeddingInvitationService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(WeddingInvitationService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('lists pending invitations for a wedding', () => {
    const weddingId = 'w-123';
    service.getPendingInvitations(weddingId).subscribe((items) => {
      expect(items.length).toBe(1);
      expect(items[0].email).toBe('partner@example.com');
    });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/${weddingId}/invitations`,
    );
    expect(req.request.method).toBe('GET');
    req.flush([
      {
        id: 'inv-1',
        weddingId,
        email: 'partner@example.com',
        role: WeddingRole.Partner,
        invitedByName: 'Owner',
        createdAt: '2026-12-18T10:00:00Z',
        expiresAt: '2026-12-25T10:00:00Z',
      },
    ]);
  });

  it('creates an invitation and returns inviteUrl', () => {
    const weddingId = 'w-123';
    service
      .createInvitation(weddingId, { email: 'planner@example.com', role: WeddingRole.Planner })
      .subscribe((inv) => {
        expect(inv.inviteUrl).toContain('/invite?token=');
        expect(inv.emailDelivered).toBe(true);
      });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/${weddingId}/invitations`,
    );
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      email: 'planner@example.com',
      role: WeddingRole.Planner,
    });
    req.flush({
      id: 'inv-2',
      weddingId,
      email: 'planner@example.com',
      role: WeddingRole.Planner,
      invitedByName: 'Owner',
      createdAt: '2026-12-18T10:00:00Z',
      expiresAt: '2026-12-25T10:00:00Z',
      inviteUrl: 'http://localhost:4200/invite?token=abc',
      emailDelivered: true,
    });
  });

  it('resends an invitation', () => {
    const weddingId = 'w-123';
    const invitationId = 'inv-2';
    service.resendInvitation(weddingId, invitationId).subscribe((inv) => {
      expect(inv.id).toBe(invitationId);
      expect(inv.emailDelivered).toBe(false);
    });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/${weddingId}/invitations/${invitationId}/resend`,
    );
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({});
    req.flush({
      id: invitationId,
      weddingId,
      email: 'planner@example.com',
      role: WeddingRole.Planner,
      invitedByName: 'Owner',
      createdAt: '2026-12-18T10:00:00Z',
      expiresAt: '2026-12-25T11:00:00Z',
      inviteUrl: 'http://localhost:4200/invite?token=xyz',
      emailDelivered: false,
    });
  });

  it('revokes an invitation', () => {
    const weddingId = 'w-123';
    const invitationId = 'inv-2';
    service.revokeInvitation(weddingId, invitationId).subscribe();

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/${weddingId}/invitations/${invitationId}`,
    );
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('previews an invitation by token query param', () => {
    service.previewInvitation('tok-123').subscribe((preview) => {
      expect(preview.status).toBe('Pending');
      expect(preview.hasExistingAccount).toBe(false);
    });

    const req = httpMock.expectOne(
      (r) =>
        r.url === `${environment.apiUrl}/api/invitations/preview` &&
        r.params.get('token') === 'tok-123',
    );
    expect(req.request.method).toBe('GET');
    req.flush({
      weddingName: 'Alex & Sam',
      inviterName: 'Alex',
      invitedEmail: 'sam@example.com',
      role: WeddingRole.Partner,
      expiresAt: '2026-12-25T10:00:00Z',
      status: 'Pending',
      hasExistingAccount: false,
    });
  });

  it('accepts an invitation with token body', () => {
    service.acceptInvitation('tok-123').subscribe((res) => {
      expect(res.weddingId).toBe('w-123');
      expect(res.role).toBe(WeddingRole.Partner);
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/invitations/accept`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ token: 'tok-123' });
    req.flush({ weddingId: 'w-123', role: WeddingRole.Partner });
  });
});
