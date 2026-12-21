import { Injectable, computed, inject, signal } from '@angular/core';
import { catchError, forkJoin, map, Observable, of, tap } from 'rxjs';
import { I18nService } from '../../../core/i18n/i18n.service';
import { Wedding } from '../models/wedding';
import { WeddingService } from './wedding';

/**
 * Shared signal store holding the user's wedding list and currently open workspace wedding.
 */
@Injectable({
  providedIn: 'root',
})
export class WeddingContextService {
  private readonly weddingService = inject(WeddingService);
  private readonly i18n = inject(I18nService);

  private readonly weddingsSignal = signal<Wedding[]>([]);
  private readonly activeWeddingSignal = signal<Wedding | null>(null);
  private readonly openTaskCountSignal = signal<number | null>(null);
  private readonly isLoadingSignal = signal(false);
  private readonly errorSignal = signal('');

  readonly weddings = this.weddingsSignal.asReadonly();
  readonly activeWedding = this.activeWeddingSignal.asReadonly();
  readonly openTaskCount = this.openTaskCountSignal.asReadonly();
  readonly isLoading = this.isLoadingSignal.asReadonly();
  readonly error = this.errorSignal.asReadonly();
  readonly activeWeddingId = computed(() => this.activeWeddingSignal()?.id ?? null);
  readonly currentUserRole = computed(() => this.activeWeddingSignal()?.currentUserRole ?? null);

  /** Updates the live open-task badge displayed in the sidebar navigation. */
  setOpenTaskCount(count: number | null): void {
    this.openTaskCountSignal.set(count);
  }

  /** Loads all weddings for the current user and refreshes `activeWedding` if it is in the list. */
  loadWeddings(): Observable<Wedding[]> {
    this.isLoadingSignal.set(true);
    this.errorSignal.set('');
    return this.weddingService.getAllWeddings().pipe(
      tap((weddings) => {
        this.weddingsSignal.set(weddings);
        const activeId = this.activeWeddingSignal()?.id;
        if (activeId) {
          const updated = weddings.find((w) => w.id === activeId);
          if (updated) {
            this.activeWeddingSignal.set(updated);
          }
        }
        this.isLoadingSignal.set(false);
      }),
      catchError((err) => {
        this.isLoadingSignal.set(false);
        this.errorSignal.set(this.i18n.t('errors.loadWeddingsFailed'));
        throw err;
      }),
    );
  }

  /**
   * Loads `weddingId` as the active workspace wedding and ensures the switcher list is populated.
   * Returns `null` on failure (missing wedding or no membership access) without throwing.
   */
  loadActiveWedding(weddingId: string): Observable<Wedding | null> {
    this.isLoadingSignal.set(true);
    this.errorSignal.set('');

    // Avoid re-fetching the switcher list when it is already cached from the hub or prior navigation.
    const weddingsRequest =
      this.weddingsSignal().length > 0
        ? of(this.weddingsSignal())
        : this.weddingService.getAllWeddings().pipe(
            tap((weddings) => this.weddingsSignal.set(weddings)),
            catchError(() => of(this.weddingsSignal())),
          );

    return forkJoin({
      weddings: weddingsRequest,
      wedding: this.weddingService.getWedding(weddingId),
    }).pipe(
      map(({ wedding }) => wedding),
      tap((wedding) => {
        this.activeWeddingSignal.set(wedding);
        // Upsert the freshly fetched wedding into the cached list so switcher labels/roles stay current.
        const existing = this.weddingsSignal();
        const idx = existing.findIndex((w) => w.id === wedding.id);
        if (idx >= 0) {
          const next = [...existing];
          next[idx] = wedding;
          this.weddingsSignal.set(next);
        } else {
          this.weddingsSignal.set([...existing, wedding]);
        }
        this.isLoadingSignal.set(false);
      }),
      catchError(() => {
        this.activeWeddingSignal.set(null);
        this.isLoadingSignal.set(false);
        this.errorSignal.set(this.i18n.t('errors.loadWeddingFailed'));
        return of(null);
      }),
    );
  }

  /** Re-fetches the currently active wedding (e.g. after editing details or changing own role). */
  refreshActiveWedding(): Observable<Wedding | null> {
    const id = this.activeWeddingSignal()?.id;
    if (!id) {
      return of(null);
    }
    return this.loadActiveWedding(id);
  }

  /** Resets all cached wedding state (called on sign-out or wedding deletion). */
  clear(): void {
    this.weddingsSignal.set([]);
    this.activeWeddingSignal.set(null);
    this.openTaskCountSignal.set(null);
    this.errorSignal.set('');
    this.isLoadingSignal.set(false);
  }
}
