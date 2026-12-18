import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  AuthResponse,
  AuthUser,
  ForgotPasswordRequest,
  LoginRequest,
  MessageResponse,
  RegisterRequest,
  ResetPasswordRequest,
} from './auth.models';

const TOKEN_STORAGE_KEY = 'wedding_manager_token';
const USER_STORAGE_KEY = 'wedding_manager_user';

/**
 * Manages JWT session state, login/registration requests, and persistent `localStorage` auth state.
 */
@Injectable({
  providedIn: 'root',
})
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly apiUrl = environment.apiUrl;

  private readonly tokenSignal = signal<string | null>(this.readStoredToken());
  private readonly userSignal = signal<AuthUser | null>(this.readStoredUser());

  readonly token = this.tokenSignal.asReadonly();
  readonly currentUser = this.userSignal.asReadonly();
  readonly isAuthenticated = computed(() => Boolean(this.tokenSignal()));

  /** Authenticates with email/password and persists the returned JWT session. */
  login(payload: LoginRequest): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${this.apiUrl}/api/auth/login`, payload)
      .pipe(tap((response) => this.persistSession(response)));
  }

  /** Registers a new user account and immediately starts a persisted session. */
  register(payload: RegisterRequest): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${this.apiUrl}/api/auth/register`, payload)
      .pipe(tap((response) => this.persistSession(response)));
  }

  /** Requests a password reset link for the given email address. */
  forgotPassword(email: string): Observable<MessageResponse> {
    const payload: ForgotPasswordRequest = { email };
    return this.http.post<MessageResponse>(`${this.apiUrl}/api/auth/forgot-password`, payload);
  }

  /** Resets a password using a single-use token from email. */
  resetPassword(token: string, newPassword: string): Observable<MessageResponse> {
    const payload: ResetPasswordRequest = { token, newPassword };
    return this.http.post<MessageResponse>(`${this.apiUrl}/api/auth/reset-password`, payload);
  }

  /** Refreshes the cached user profile from `/api/auth/me`. */
  refreshMe(): Observable<AuthUser> {
    return this.http.get<AuthUser>(`${this.apiUrl}/api/auth/me`).pipe(
      tap((user) => this.updateCurrentUser(user)),
    );
  }

  /** Updates the stored JWT token and user profile (e.g. after email change). */
  updateSession(response: AuthResponse): void {
    this.persistSession(response);
  }

  /** Updates only the cached user profile signal and `localStorage` entry. */
  updateCurrentUser(user: AuthUser): void {
    this.userSignal.set(user);
    this.writeStoredUser(user);
  }

  /** Clears stored credentials and optionally navigates back to `/login`. */
  logout(redirectToLogin = true): void {
    localStorage.removeItem(TOKEN_STORAGE_KEY);
    localStorage.removeItem(USER_STORAGE_KEY);
    this.tokenSignal.set(null);
    this.userSignal.set(null);
    if (redirectToLogin) {
      void this.router.navigate(['/login']);
    }
  }

  private persistSession(response: AuthResponse): void {
    localStorage.setItem(TOKEN_STORAGE_KEY, response.token);
    this.writeStoredUser(response.user);
    this.tokenSignal.set(response.token);
    this.userSignal.set(response.user);
  }

  private readStoredToken(): string | null {
    try {
      return localStorage.getItem(TOKEN_STORAGE_KEY);
    } catch {
      // Fall back safely in SSR/restricted test environments without localStorage.
      return null;
    }
  }

  private readStoredUser(): AuthUser | null {
    try {
      const raw = localStorage.getItem(USER_STORAGE_KEY);
      return raw ? (JSON.parse(raw) as AuthUser) : null;
    } catch {
      return null;
    }
  }

  private writeStoredUser(user: AuthUser): void {
    try {
      localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(user));
    } catch {
      // Ignore storage failures in restricted test environments.
    }
  }
}
