import { Injectable, computed, inject, signal } from '@angular/core';
import { catchError, forkJoin, map, Observable, of, tap } from 'rxjs';
import { Wedding } from '../models/wedding';
import { WeddingService } from './wedding';

@Injectable({
  providedIn: 'root',
})
export class WeddingContextService {
  private readonly weddingService = inject(WeddingService);

  private readonly weddingsSignal = signal<Wedding[]>([]);
  private readonly activeWeddingSignal = signal<Wedding | null>(null);
  private readonly isLoadingSignal = signal(false);
  private readonly errorSignal = signal('');

  readonly weddings = this.weddingsSignal.asReadonly();
  readonly activeWedding = this.activeWeddingSignal.asReadonly();
  readonly isLoading = this.isLoadingSignal.asReadonly();
  readonly error = this.errorSignal.asReadonly();
  readonly activeWeddingId = computed(() => this.activeWeddingSignal()?.id ?? null);
  readonly currentUserRole = computed(() => this.activeWeddingSignal()?.currentUserRole ?? null);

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
        this.errorSignal.set('We could not load your weddings. Please try again.');
        throw err;
      }),
    );
  }

  loadActiveWedding(weddingId: string): Observable<Wedding | null> {
    this.isLoadingSignal.set(true);
    this.errorSignal.set('');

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
        this.errorSignal.set('This wedding could not be loaded or you do not have access.');
        return of(null);
      }),
    );
  }

  refreshActiveWedding(): Observable<Wedding | null> {
    const id = this.activeWeddingSignal()?.id;
    if (!id) {
      return of(null);
    }
    return this.loadActiveWedding(id);
  }

  clear(): void {
    this.weddingsSignal.set([]);
    this.activeWeddingSignal.set(null);
    this.errorSignal.set('');
    this.isLoadingSignal.set(false);
  }
}
