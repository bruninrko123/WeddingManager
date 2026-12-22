import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { WeddingRole } from '../../../../core/auth/auth.models';
import { AuthService } from '../../../../core/auth/auth.service';
import { Wedding } from '../../models/wedding';
import { JoinRequestStatus, WeddingJoinRequest } from '../../models/wedding-join-link';
import { WeddingMember } from '../../models/wedding-member';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingInvitationService } from '../../services/wedding-invitation';
import { WeddingJoinLinkService } from '../../services/wedding-join-link';
import { WeddingMemberService } from '../../services/wedding-member';
import { WeddingPeopleComponent } from './wedding-people';

describe('WeddingPeopleComponent', () => {
  let joinLinkServiceMock: {
    getShareLink: ReturnType<typeof vi.fn>;
    enableOrRotateShareLink: ReturnType<typeof vi.fn>;
    disableShareLink: ReturnType<typeof vi.fn>;
    getPendingJoinRequests: ReturnType<typeof vi.fn>;
    approveJoinRequest: ReturnType<typeof vi.fn>;
    rejectJoinRequest: ReturnType<typeof vi.fn>;
  };
  let currentUserRole: ReturnType<typeof signal<WeddingRole | null>>;

  const wedding: Wedding = {
    id: 'w-1',
    name: 'Olive Grove',
    weddingDate: '2027-06-15',
    location: 'Lisbon',
    defaultLanguage: 'en',
    currentUserRole: WeddingRole.Owner,
  };

  const ownerMember: WeddingMember = {
    userId: 'u-owner',
    name: 'Owner User',
    email: 'owner@example.com',
    bio: null,
    hasProfileImage: false,
    role: WeddingRole.Owner,
    joinedAt: '2026-12-01T10:00:00Z',
  };

  const pendingRequest: WeddingJoinRequest = {
    id: 'req-1',
    weddingId: 'w-1',
    userId: 'u-req',
    userName: 'Paula Planner',
    userEmail: 'paula@example.com',
    hasProfileImage: false,
    status: JoinRequestStatus.Pending,
    requestedAt: '2026-12-20T12:00:00Z',
  };

  async function createComponent(role: WeddingRole) {
    currentUserRole.set(role);

    await TestBed.configureTestingModule({
      imports: [WeddingPeopleComponent],
      providers: [
        provideRouter([]),
        {
          provide: WeddingContextService,
          useValue: {
            activeWedding: signal<Wedding | null>({ ...wedding, currentUserRole: role }),
            activeWeddingId: signal<string | null>('w-1'),
            currentUserRole,
            refreshActiveWedding: vi.fn().mockReturnValue(of(null)),
          },
        },
        {
          provide: AuthService,
          useValue: {
            currentUser: signal({ id: 'u-owner', name: 'Owner User', email: 'owner@example.com' }),
          },
        },
        {
          provide: WeddingMemberService,
          useValue: {
            getMembers: vi.fn().mockReturnValue(of([ownerMember])),
            updateMemberRole: vi.fn(),
            removeMember: vi.fn(),
          },
        },
        {
          provide: WeddingInvitationService,
          useValue: {
            getPendingInvitations: vi.fn().mockReturnValue(of([])),
            createInvitation: vi.fn(),
            resendInvitation: vi.fn(),
            revokeInvitation: vi.fn(),
          },
        },
        {
          provide: WeddingJoinLinkService,
          useValue: joinLinkServiceMock,
        },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(WeddingPeopleComponent);
    fixture.detectChanges();
    return { fixture, component: fixture.componentInstance };
  }

  beforeEach(() => {
    currentUserRole = signal<WeddingRole | null>(WeddingRole.Owner);
    joinLinkServiceMock = {
      getShareLink: vi.fn().mockReturnValue(
        of({ weddingId: 'w-1', isEnabled: false, shareUrl: null, updatedAt: null }),
      ),
      enableOrRotateShareLink: vi.fn().mockReturnValue(
        of({
          weddingId: 'w-1',
          isEnabled: true,
          shareUrl: 'http://localhost:4200/join?code=newcode',
          updatedAt: '2026-12-21T10:00:00Z',
        }),
      ),
      disableShareLink: vi.fn().mockReturnValue(of(void 0)),
      getPendingJoinRequests: vi.fn().mockReturnValue(of([pendingRequest])),
      approveJoinRequest: vi.fn().mockReturnValue(
        of({
          userId: 'u-req',
          name: 'Paula Planner',
          email: 'paula@example.com',
          bio: null,
          hasProfileImage: false,
          role: WeddingRole.Planner,
          joinedAt: '2026-12-21T10:15:00Z',
        } satisfies WeddingMember),
      ),
      rejectJoinRequest: vi.fn().mockReturnValue(of(void 0)),
    };
  });

  it('shows shareable link and join requests for Owners and hides them for Partners', async () => {
    const ownerView = await createComponent(WeddingRole.Owner);
    expect(joinLinkServiceMock.getShareLink).toHaveBeenCalledWith('w-1');
    expect(joinLinkServiceMock.getPendingJoinRequests).toHaveBeenCalledWith('w-1');
    expect((ownerView.fixture.nativeElement as HTMLElement).textContent).toContain(
      'Shareable Invite Link'.toUpperCase(),
    );
    expect((ownerView.fixture.nativeElement as HTMLElement).textContent).toContain('Paula Planner');

    TestBed.resetTestingModule();
    joinLinkServiceMock.getShareLink.mockClear();
    joinLinkServiceMock.getPendingJoinRequests.mockClear();

    const partnerView = await createComponent(WeddingRole.Partner);
    expect(joinLinkServiceMock.getShareLink).not.toHaveBeenCalled();
    expect(joinLinkServiceMock.getPendingJoinRequests).not.toHaveBeenCalled();
    expect((partnerView.fixture.nativeElement as HTMLElement).textContent).not.toContain(
      'Share a link with owner approval',
    );
  });

  it('generates and disables the shareable link for Owners', async () => {
    const { fixture, component } = await createComponent(WeddingRole.Owner);

    component.enableOrRotateShareLink();
    fixture.detectChanges();

    expect(joinLinkServiceMock.enableOrRotateShareLink).toHaveBeenCalledWith('w-1');
    expect(component.shareLink()?.isEnabled).toBe(true);
    expect(component.shareLink()?.shareUrl).toBe('http://localhost:4200/join?code=newcode');

    component.disableShareLink();
    fixture.detectChanges();

    expect(joinLinkServiceMock.disableShareLink).toHaveBeenCalledWith('w-1');
    expect(component.shareLink()?.isEnabled).toBe(false);
    expect(component.shareLink()?.shareUrl).toBeNull();
  });

  it('approves a join request with chosen role and adds the member live', async () => {
    const { fixture, component } = await createComponent(WeddingRole.Owner);

    component.onRequestRoleChange('req-1', {
      target: { value: String(WeddingRole.Planner) },
    } as unknown as Event);
    component.approveJoinRequest(pendingRequest);
    fixture.detectChanges();

    expect(joinLinkServiceMock.approveJoinRequest).toHaveBeenCalledWith('w-1', 'req-1', {
      role: WeddingRole.Planner,
    });
    expect(component.joinRequests()).toHaveLength(0);
    expect(component.members().map((m) => m.userId)).toEqual(['u-owner', 'u-req']);
    expect(component.members().find((m) => m.userId === 'u-req')?.role).toBe(WeddingRole.Planner);
  });

  it('rejects a join request without adding a member', async () => {
    const { fixture, component } = await createComponent(WeddingRole.Owner);

    component.rejectJoinRequest(pendingRequest);
    fixture.detectChanges();

    expect(joinLinkServiceMock.rejectJoinRequest).toHaveBeenCalledWith('w-1', 'req-1');
    expect(component.joinRequests()).toHaveLength(0);
    expect(component.members().map((m) => m.userId)).toEqual(['u-owner']);
  });
});
