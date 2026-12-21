import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthResponse, AuthUser } from '../auth/auth.models';
import { AuthService } from '../auth/auth.service';
import type { AppLanguage } from '../i18n/i18n.types';
import { UserAvatarService } from './user-avatar.service';

export interface UpdateProfileRequest {
  name: string;
  bio: string | null;
}

export interface UpdateEmailRequest {
  newEmail: string;
  currentPassword: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

/**
 * HTTP client for managing the signed-in user's profile, email, password, and avatar.
 */
@Injectable({
  providedIn: 'root',
})
export class AccountService {
  private readonly http = inject(HttpClient);
  private readonly authService = inject(AuthService);
  private readonly avatarService = inject(UserAvatarService);
  private readonly apiUrl = environment.apiUrl;

  /** Updates display name and short bio, syncing the cached user profile. */
  updateProfile(payload: UpdateProfileRequest): Observable<AuthUser> {
    return this.http
      .put<AuthUser>(`${this.apiUrl}/api/account/profile`, payload)
      .pipe(tap((user) => this.authService.updateCurrentUser(user)));
  }

  /** Updates the user's preferred UI/email language and syncs the cached user profile. */
  updateLanguage(preferredLanguage: AppLanguage): Observable<AuthUser> {
    return this.http
      .put<AuthUser>(`${this.apiUrl}/api/account/language`, { preferredLanguage })
      .pipe(tap((user) => this.authService.updateCurrentUser(user)));
  }

  /** Updates the user's email and stores the refreshed JWT session. */
  updateEmail(payload: UpdateEmailRequest): Observable<AuthResponse> {
    return this.http
      .put<AuthResponse>(`${this.apiUrl}/api/account/email`, payload)
      .pipe(tap((response) => this.authService.updateSession(response)));
  }

  /** Changes the signed-in user's password. */
  changePassword(payload: ChangePasswordRequest): Observable<void> {
    return this.http.put<void>(`${this.apiUrl}/api/account/password`, payload);
  }

  /** Uploads a new profile avatar image and invalidates the avatar blob cache. */
  uploadAvatar(file: File): Observable<AuthUser> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http.post<AuthUser>(`${this.apiUrl}/api/account/avatar`, formData).pipe(
      tap((user) => {
        this.authService.updateCurrentUser(user);
        this.avatarService.invalidate(user.id);
      }),
    );
  }

  /** Deletes the user's profile avatar image and invalidates the avatar blob cache. */
  deleteAvatar(): Observable<AuthUser> {
    return this.http.delete<AuthUser>(`${this.apiUrl}/api/account/avatar`).pipe(
      tap((user) => {
        this.authService.updateCurrentUser(user);
        this.avatarService.invalidate(user.id);
      }),
    );
  }
}
