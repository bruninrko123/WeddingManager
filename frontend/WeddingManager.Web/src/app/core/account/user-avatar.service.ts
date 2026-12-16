import { HttpClient } from '@angular/common/http';
import { Injectable, OnDestroy, inject, signal } from '@angular/core';
import { Observable, catchError, map, of, shareReplay, tap } from 'rxjs';
import { environment } from '../../../environments/environment';

/**
 * Fetches and caches authenticated user avatar object URLs from `/api/users/{userId}/avatar`.
 */
@Injectable({
  providedIn: 'root',
})
export class UserAvatarService implements OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  private readonly cache = new Map<string, string | null>();
  private readonly inFlight = new Map<string, Observable<string | null>>();

  /** Increments whenever an avatar entry is invalidated or cleared so views re-query cleanly. */
  readonly version = signal(0);

  /** Returns a cached object URL or fetches the user's avatar blob once. */
  getAvatarUrl(userId: string): Observable<string | null> {
    if (!userId) return of(null);
    if (this.cache.has(userId)) {
      return of(this.cache.get(userId) ?? null);
    }

    const pending = this.inFlight.get(userId);
    if (pending) return pending;

    const request$ = this.http
      .get(`${this.apiUrl}/api/users/${userId}/avatar`, { responseType: 'blob' })
      .pipe(
        map((blob) => (blob && blob.size > 0 ? URL.createObjectURL(blob) : null)),
        tap((url) => {
          const previous = this.cache.get(userId);
          if (previous) {
            URL.revokeObjectURL(previous);
          }
          this.cache.set(userId, url);
          this.inFlight.delete(userId);
        }),
        catchError(() => {
          this.cache.set(userId, null);
          this.inFlight.delete(userId);
          return of(null);
        }),
        shareReplay(1),
      );

    this.inFlight.set(userId, request$);
    return request$;
  }

  /** Revokes and clears a user's cached avatar URL so the next read re-fetches from the API. */
  invalidate(userId: string): void {
    const existing = this.cache.get(userId);
    if (existing) {
      URL.revokeObjectURL(existing);
    }
    this.cache.delete(userId);
    this.inFlight.delete(userId);
    this.version.update((v) => v + 1);
  }

  /** Revokes all cached object URLs (e.g., on sign-out). */
  clearAll(): void {
    for (const url of this.cache.values()) {
      if (url) {
        URL.revokeObjectURL(url);
      }
    }
    this.cache.clear();
    this.inFlight.clear();
    this.version.update((v) => v + 1);
  }

  /** Derives 1-2 uppercase initials for avatar fallbacks. */
  getInitials(name: string | null | undefined): string {
    const cleaned = (name ?? '').trim();
    if (!cleaned) return '?';
    const parts = cleaned.split(/\s+/).filter(Boolean);
    if (parts.length === 1) {
      return parts[0].slice(0, 2).toUpperCase();
    }
    return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
  }

  ngOnDestroy(): void {
    this.clearAll();
  }
}
