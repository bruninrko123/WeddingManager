import { Injectable, OnDestroy, signal } from '@angular/core';
import { ParsedApiError } from './api-error';

export interface ErrorToastItem {
  id: number;
  message: string;
  status?: number;
  errorCode?: string;
  errorId?: string;
  traceId?: string;
  isServerError: boolean;
}

const MAX_VISIBLE_TOASTS = 3;
const AUTO_DISMISS_MS = 8000;
const DEDUPE_WINDOW_MS = 3000;

/**
 * Signal-backed notification queue for cross-cutting API error toasts (5xx, 403, and network errors).
 */
@Injectable({ providedIn: 'root' })
export class ErrorNotificationService implements OnDestroy {
  private readonly notificationsSignal = signal<ErrorToastItem[]>([]);
  private readonly timers = new Map<number, ReturnType<typeof setTimeout>>();
  private readonly recentKeys = new Map<string, number>();
  private nextId = 1;

  readonly notifications = this.notificationsSignal.asReadonly();

  notify(error: ParsedApiError): void {
    const now = Date.now();
    const dedupeKey = `${error.status ?? ''}|${error.errorId ?? ''}|${error.message}`;
    const lastShownAt = this.recentKeys.get(dedupeKey);
    if (lastShownAt !== undefined && now - lastShownAt < DEDUPE_WINDOW_MS) {
      return;
    }

    this.recentKeys.set(dedupeKey, now);
    this.pruneRecentKeys(now);

    const id = this.nextId++;
    const item: ErrorToastItem = {
      id,
      message: error.message,
      status: error.status,
      errorCode: error.errorCode,
      errorId: error.errorId,
      traceId: error.traceId,
      isServerError: error.isServerError,
    };

    const current = this.notificationsSignal();
    const nextList = [...current, item];
    while (nextList.length > MAX_VISIBLE_TOASTS) {
      const removed = nextList.shift();
      if (removed) {
        this.clearTimer(removed.id);
      }
    }

    this.notificationsSignal.set(nextList);

    const timer = setTimeout(() => {
      this.dismiss(id);
    }, AUTO_DISMISS_MS);
    this.timers.set(id, timer);
  }

  dismiss(id: number): void {
    this.clearTimer(id);
    this.notificationsSignal.update((items) => items.filter((item) => item.id !== id));
  }

  clear(): void {
    for (const timer of this.timers.values()) {
      clearTimeout(timer);
    }
    this.timers.clear();
    this.recentKeys.clear();
    this.notificationsSignal.set([]);
  }

  ngOnDestroy(): void {
    this.clear();
  }

  private clearTimer(id: number): void {
    const timer = this.timers.get(id);
    if (timer !== undefined) {
      clearTimeout(timer);
      this.timers.delete(id);
    }
  }

  private pruneRecentKeys(now: number): void {
    for (const [key, timestamp] of this.recentKeys.entries()) {
      if (now - timestamp >= DEDUPE_WINDOW_MS) {
        this.recentKeys.delete(key);
      }
    }
  }
}
