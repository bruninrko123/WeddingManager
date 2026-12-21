import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { WeddingRole } from '../../../core/auth/auth.models';
import { environment } from '../../../../environments/environment';
import { JoinRequestStatus } from '../models/wedding-join-link';
import { WeddingJoinLinkService } from './wedding-join-link';

describe('WeddingJoinLinkService', () => {
  let service: WeddingJoinLinkService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(WeddingJoinLinkService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('gets share link status for a wedding', () => {
    service.getShareLink('w-1').subscribe((res) => {
      expect(res.isEnabled).toBe(true);
      expect(res.shareUrl).toContain('/join?code=abc');
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/weddings/w-1/share-link`);
    expect(req.request.method).toBe('GET');
    req.flush({
      weddingId: 'w-1',
      isEnabled: true,
      shareUrl: 'http://localhost:4200/join?code=abc',
      updatedAt: '2026-12-21T10:00:00Z',
    });
  });

  it('enables or rotates a share link', () => {
    service.enableOrRotateShareLink('w-1').subscribe((res) => {
      expect(res.isEnabled).toBe(true);
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/weddings/w-1/share-link`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({});
    req.flush({
      weddingId: 'w-1',
      isEnabled: true,
      shareUrl: 'http://localhost:4200/join?code=xyz',
      updatedAt: '2026-12-21T10:05:00Z',
    });
  });

  it('disables a share link', () => {
    service.disableShareLink('w-1').subscribe();

    const req = httpMock.expectOne(`${environment.apiUrl}/api/weddings/w-1/share-link`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('previews a share link by code query param', () => {
    service.previewShareLink('code-123').subscribe((preview) => {
      expect(preview.isActive).toBe(true);
      expect(preview.weddingName).toBe('Olive Grove');
    });

    const req = httpMock.expectOne(
      (r) =>
        r.url === `${environment.apiUrl}/api/join-links/preview` &&
        r.params.get('code') === 'code-123',
    );
    expect(req.request.method).toBe('GET');
    req.flush({ weddingName: 'Olive Grove', isActive: true });
  });

  it('submits a join request with code body', () => {
    service.submitJoinRequest('code-123').subscribe((submission) => {
      expect(submission.status).toBe(JoinRequestStatus.Pending);
      expect(submission.weddingId).toBe('w-1');
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/join-links/request`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ code: 'code-123' });
    req.flush({
      requestId: 'req-1',
      weddingId: 'w-1',
      weddingName: 'Olive Grove',
      status: JoinRequestStatus.Pending,
      requestedAt: '2026-12-21T10:00:00Z',
    });
  });

  it('lists pending join requests', () => {
    service.getPendingJoinRequests('w-1').subscribe((items) => {
      expect(items.length).toBe(1);
      expect(items[0].userName).toBe('Paula');
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/weddings/w-1/join-requests`);
    expect(req.request.method).toBe('GET');
    req.flush([
      {
        id: 'req-1',
        weddingId: 'w-1',
        userId: 'u-2',
        userName: 'Paula',
        userEmail: 'paula@example.com',
        hasProfileImage: false,
        status: JoinRequestStatus.Pending,
        requestedAt: '2026-12-21T10:00:00Z',
      },
    ]);
  });

  it('approves a join request with selected role', () => {
    service
      .approveJoinRequest('w-1', 'req-1', { role: WeddingRole.Planner })
      .subscribe((member) => {
        expect(member.userId).toBe('u-2');
        expect(member.role).toBe(WeddingRole.Planner);
      });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/w-1/join-requests/req-1/approve`,
    );
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ role: WeddingRole.Planner });
    req.flush({
      userId: 'u-2',
      name: 'Paula',
      email: 'paula@example.com',
      hasProfileImage: false,
      role: WeddingRole.Planner,
      joinedAt: '2026-12-21T10:10:00Z',
    });
  });

  it('rejects a join request', () => {
    service.rejectJoinRequest('w-1', 'req-1').subscribe();

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/w-1/join-requests/req-1/reject`,
    );
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({});
    req.flush(null);
  });
});
