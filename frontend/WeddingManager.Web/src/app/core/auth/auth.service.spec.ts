import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { AuthService } from './auth.service';
import { environment } from '../../../environments/environment';

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('sends forgot-password request with email payload', () => {
    service.forgotPassword('alex@example.com').subscribe((res) => {
      expect(res.message).toContain('reset link');
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/auth/forgot-password`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ email: 'alex@example.com' });
    req.flush({
      message: 'If an account with that email exists, a password reset link has been sent.',
    });
  });

  it('sends reset-password request with token and newPassword', () => {
    service.resetPassword('raw-reset-token', 'newStrongPass123').subscribe((res) => {
      expect(res.message).toContain('reset');
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/auth/reset-password`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      token: 'raw-reset-token',
      newPassword: 'newStrongPass123',
    });
    req.flush({ message: 'Your password has been reset. You can now sign in.' });
  });

  it('forwards preferredLanguage on register and persists returned user language', () => {
    service
      .register({
        name: 'Lucas',
        email: 'lucas@example.com',
        password: 'Password123!',
        preferredLanguage: 'pt-BR',
      })
      .subscribe((res) => {
        expect(res.user.preferredLanguage).toBe('pt-BR');
      });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/auth/register`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      name: 'Lucas',
      email: 'lucas@example.com',
      password: 'Password123!',
      preferredLanguage: 'pt-BR',
    });
    req.flush({
      token: 'jwt-123',
      user: {
        id: 'u-1',
        name: 'Lucas',
        email: 'lucas@example.com',
        preferredLanguage: 'pt-BR',
      },
    });

    expect(service.currentUser()?.preferredLanguage).toBe('pt-BR');
  });
});
