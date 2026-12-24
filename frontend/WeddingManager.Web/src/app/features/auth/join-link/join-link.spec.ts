import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { AuthUser } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth.service';
import { I18nService } from '../../../core/i18n/i18n.service';
import { JoinRequestStatus } from '../../wedding/models/wedding-join-link';
import { WeddingJoinLinkService } from '../../wedding/services/wedding-join-link';
import { JoinLinkComponent } from './join-link';

describe('JoinLinkComponent', () => {
  let joinLinkServiceMock: {
    previewShareLink: ReturnType<typeof vi.fn>;
    submitJoinRequest: ReturnType<typeof vi.fn>;
  };
  let isAuthenticated: ReturnType<typeof signal<boolean>>;
  let currentUser: ReturnType<typeof signal<AuthUser | null>>;

  async function createComponent(queryParams: Record<string, string>) {
    await TestBed.configureTestingModule({
      imports: [JoinLinkComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap(queryParams) } },
        },
        {
          provide: AuthService,
          useValue: {
            isAuthenticated,
            currentUser,
            logout: vi.fn(),
          },
        },
        {
          provide: WeddingJoinLinkService,
          useValue: joinLinkServiceMock,
        },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(JoinLinkComponent);
    fixture.detectChanges();
    return { fixture, component: fixture.componentInstance };
  }

  beforeEach(() => {
    localStorage.clear();
    isAuthenticated = signal(false);
    currentUser = signal<AuthUser | null>(null);
    joinLinkServiceMock = {
      previewShareLink: vi.fn().mockReturnValue(
        of({ weddingName: 'Villa Wedding', isActive: true }),
      ),
      submitJoinRequest: vi.fn().mockReturnValue(
        of({
          requestId: 'req-1',
          weddingId: 'w-1',
          weddingName: 'Villa Wedding',
          status: JoinRequestStatus.Pending,
          requestedAt: '2026-12-21T10:00:00Z',
        }),
      ),
    };
  });

  it('shows active preview and auth links with joinCode for logged-out visitors', async () => {
    const { fixture, component } = await createComponent({ code: 'abc123' });

    expect(component.pageState()).toBe('ready');
    expect(component.weddingName()).toBe('Villa Wedding');
    expect(joinLinkServiceMock.submitJoinRequest).not.toHaveBeenCalled();

    const html = fixture.nativeElement as HTMLElement;
    const registerLink = html.querySelector('a[href*="/register"]');
    const loginLink = html.querySelector('a[href*="/login"]');
    expect(registerLink?.getAttribute('href')).toContain('joinCode=abc123');
    expect(loginLink?.getAttribute('href')).toContain('joinCode=abc123');
  });

  it('shows inactive state when link is disabled or invalid', async () => {
    joinLinkServiceMock.previewShareLink.mockReturnValue(
      of({ weddingName: '', isActive: false }),
    );
    const { component } = await createComponent({ code: 'dead-code' });

    expect(component.pageState()).toBe('inactive');
  });

  it('submits join request and renders waiting-for-approval state when authenticated', async () => {
    isAuthenticated.set(true);
    currentUser.set({ id: 'u-1', name: 'Guest', email: 'guest@example.com' });

    const { fixture, component } = await createComponent({ code: 'abc123' });
    component.requestToJoin();
    fixture.detectChanges();

    expect(joinLinkServiceMock.submitJoinRequest).toHaveBeenCalledWith('abc123');
    expect(component.pageState()).toBe('submitted');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain(
      'Request Sent — Waiting for Owner Approval',
    );
  });

  it('auto-submits join request when returning from login/register with submit=1', async () => {
    isAuthenticated.set(true);
    currentUser.set({ id: 'u-1', name: 'Guest', email: 'guest@example.com' });

    const { component } = await createComponent({ code: 'abc123', submit: '1' });

    expect(joinLinkServiceMock.submitJoinRequest).toHaveBeenCalledWith('abc123');
    expect(component.pageState()).toBe('submitted');
  });

  it('handles already_member 409 response cleanly', async () => {
    isAuthenticated.set(true);
    currentUser.set({ id: 'u-1', name: 'Member', email: 'member@example.com' });
    joinLinkServiceMock.submitJoinRequest.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: { errorCode: 'already_member', detail: 'You are already a member.' },
          }),
      ),
    );

    const { component } = await createComponent({ code: 'abc123', submit: '1' });
    expect(component.pageState()).toBe('already-member');
  });

  it('handles request_already_pending 409 response cleanly', async () => {
    isAuthenticated.set(true);
    currentUser.set({ id: 'u-1', name: 'Guest', email: 'guest@example.com' });
    joinLinkServiceMock.submitJoinRequest.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: {
              errorCode: 'request_already_pending',
              detail: 'You already have a pending request.',
            },
          }),
      ),
    );

    const { component } = await createComponent({ code: 'abc123', submit: '1' });
    expect(component.pageState()).toBe('already-pending');
  });

  it('applies preview defaultLanguage for fresh guests and lets ?lang= override it', async () => {
    const waitForLang = async (i18n: I18nService, expected: string): Promise<void> => {
      for (let i = 0; i < 25; i++) {
        if (i18n.language() === expected) return;
        await new Promise((resolve) => setTimeout(resolve, 20));
      }
    };

    joinLinkServiceMock.previewShareLink.mockReturnValue(
      of({ weddingName: 'Casa Solar', isActive: true, defaultLanguage: 'pt-BR' }),
    );
    await createComponent({ code: 'abc123' });
    const i18n = TestBed.inject(I18nService);
    await waitForLang(i18n, 'pt-BR');
    expect(i18n.language()).toBe('pt-BR');
    expect(localStorage.getItem('wedpilot.lang')).toBeNull();

    TestBed.resetTestingModule();
    localStorage.clear();
    joinLinkServiceMock.previewShareLink.mockReturnValue(
      of({ weddingName: 'Casa Solar', isActive: true, defaultLanguage: 'pt-BR' }),
    );
    await createComponent({ code: 'abc123', lang: 'es' });
    const i18nOverride = TestBed.inject(I18nService);
    await waitForLang(i18nOverride, 'es');
    expect(i18nOverride.language()).toBe('es');
    expect(localStorage.getItem('wedpilot.lang')).toBeNull();
  });
});
