import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { environment } from '../../../environments/environment';
import { AuthService } from '../auth/auth.service';
import { AccountService } from './account.service';
import { UserAvatarService } from './user-avatar.service';

describe('AccountService', () => {
  let service: AccountService;
  let httpMock: HttpTestingController;
  let authService: AuthService;
  let avatarService: UserAvatarService;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    service = TestBed.inject(AccountService);
    httpMock = TestBed.inject(HttpTestingController);
    authService = TestBed.inject(AuthService);
    avatarService = TestBed.inject(UserAvatarService);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('updates profile and syncs AuthService currentUser', () => {
    const updatedUser = {
      id: 'user-1',
      name: 'Alice Updated',
      email: 'alice@example.com',
      bio: 'Bride & coordinator',
      hasProfileImage: false,
    };

    let result: unknown;
    service.updateProfile({ name: 'Alice Updated', bio: 'Bride & coordinator' }).subscribe((res) => {
      result = res;
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/account/profile`);
    expect(req.request.method).toBe('PUT');
    req.flush(updatedUser);

    expect(result).toEqual(updatedUser);
    expect(authService.currentUser()).toEqual(updatedUser);
  });

  it('updates email and refreshes stored JWT + user session', () => {
    const session = {
      token: 'new-jwt-token',
      user: {
        id: 'user-1',
        name: 'Alice',
        email: 'newalice@example.com',
        bio: null,
        hasProfileImage: false,
      },
    };

    service
      .updateEmail({ newEmail: 'newalice@example.com', currentPassword: 'secret123' })
      .subscribe();

    const req = httpMock.expectOne(`${environment.apiUrl}/api/account/email`);
    expect(req.request.method).toBe('PUT');
    req.flush(session);

    expect(authService.token()).toBe('new-jwt-token');
    expect(authService.currentUser()?.email).toBe('newalice@example.com');
  });

  it('sends password change request', () => {
    let completed = false;
    service
      .changePassword({ currentPassword: 'old-password', newPassword: 'new-password' })
      .subscribe(() => {
        completed = true;
      });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/account/password`);
    expect(req.request.method).toBe('PUT');
    req.flush(null);

    expect(completed).toBe(true);
  });

  it('uploads and deletes avatar while invalidating avatar cache', () => {
    const invalidateSpy = vi.spyOn(avatarService, 'invalidate');
    const file = new File(['avatar-bytes'], 'avatar.png', { type: 'image/png' });

    service.uploadAvatar(file).subscribe();
    const uploadReq = httpMock.expectOne(`${environment.apiUrl}/api/account/avatar`);
    expect(uploadReq.request.method).toBe('POST');
    uploadReq.flush({
      id: 'user-1',
      name: 'Alice',
      email: 'alice@example.com',
      bio: null,
      hasProfileImage: true,
    });

    expect(invalidateSpy).toHaveBeenCalledWith('user-1');
    expect(authService.currentUser()?.hasProfileImage).toBe(true);

    service.deleteAvatar().subscribe();
    const deleteReq = httpMock.expectOne(`${environment.apiUrl}/api/account/avatar`);
    expect(deleteReq.request.method).toBe('DELETE');
    deleteReq.flush({
      id: 'user-1',
      name: 'Alice',
      email: 'alice@example.com',
      bio: null,
      hasProfileImage: false,
    });

    expect(invalidateSpy).toHaveBeenCalledTimes(2);
    expect(authService.currentUser()?.hasProfileImage).toBe(false);
  });

  it('updates preferred language and syncs AuthService currentUser', () => {
    const updatedUser = {
      id: 'user-1',
      name: 'Alice',
      email: 'alice@example.com',
      bio: null,
      hasProfileImage: false,
      preferredLanguage: 'es' as const,
    };

    service.updateLanguage('es').subscribe((res) => {
      expect(res.preferredLanguage).toBe('es');
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/account/language`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ preferredLanguage: 'es' });
    req.flush(updatedUser);

    expect(authService.currentUser()?.preferredLanguage).toBe('es');
  });
});
