import { ErrorHandler, Injectable } from '@angular/core';

export const CHUNK_RELOAD_STORAGE_KEY = 'wedpilot.chunkReloadAt';
export const DEFAULT_CHUNK_RELOAD_COOLDOWN_MS = 15_000;

const CHUNK_ERROR_PATTERNS = [
  /failed to fetch dynamically imported module/i,
  /importing a module script failed/i,
  /error loading dynamically imported module/i,
  /chunkloaderror/i,
  /loading chunk [\w-]+ failed/i,
];

export interface ChunkRecoveryOptions {
  targetUrl?: string;
  storage?: Storage | null;
  reload?: (url?: string) => void;
  now?: () => number;
  cooldownMs?: number;
}

/**
 * Unwraps nested rejection/cause objects and returns true if the error looks like a
 * missing/stale lazy JS chunk after a production deploy.
 */
export function isChunkLoadError(error: unknown): boolean {
  const seen = new Set<unknown>();
  let current: unknown = error;

  while (current != null && !seen.has(current)) {
    seen.add(current);

    if (typeof current === 'string') {
      const text = current;
      return CHUNK_ERROR_PATTERNS.some((pattern) => pattern.test(text));
    }

    if (typeof current === 'object') {
      const record = current as {
        name?: unknown;
        message?: unknown;
        rejection?: unknown;
        cause?: unknown;
      };

      const name = typeof record.name === 'string' ? record.name : '';
      const message = typeof record.message === 'string' ? record.message : '';
      if (CHUNK_ERROR_PATTERNS.some((pattern) => pattern.test(name) || pattern.test(message))) {
        return true;
      }

      if (record.rejection !== undefined) {
        current = record.rejection;
        continue;
      }

      if (record.cause !== undefined) {
        current = record.cause;
        continue;
      }
    }

    break;
  }

  return false;
}

function getSafeRelativeUrl(targetUrl: string | undefined): string | undefined {
  if (!targetUrl) return undefined;
  const trimmed = targetUrl.trim();
  if (!trimmed.startsWith('/') || trimmed.startsWith('//')) return undefined;
  return trimmed;
}

function getDefaultSessionStorage(): Storage | null {
  try {
    return typeof sessionStorage !== 'undefined' ? sessionStorage : null;
  } catch {
    return null;
  }
}

/**
 * Reloads the page at most once per cooldown window when a stale lazy-loaded chunk fails to load.
 * Returns true if a recovery reload/navigation was triggered.
 */
export function tryRecoverFromChunkLoadError(
  error: unknown,
  options?: ChunkRecoveryOptions,
): boolean {
  if (!isChunkLoadError(error)) {
    return false;
  }

  const now = (options?.now ?? Date.now)();
  const cooldownMs = options?.cooldownMs ?? DEFAULT_CHUNK_RELOAD_COOLDOWN_MS;
  const storage = options?.storage === undefined ? getDefaultSessionStorage() : options.storage;

  if (storage) {
    try {
      const lastAttemptRaw = storage.getItem(CHUNK_RELOAD_STORAGE_KEY);
      const lastAttempt = lastAttemptRaw ? Number(lastAttemptRaw) : Number.NaN;
      if (Number.isFinite(lastAttempt) && now - lastAttempt < cooldownMs) {
        return false;
      }
      storage.setItem(CHUNK_RELOAD_STORAGE_KEY, String(now));
    } catch {
      // If sessionStorage is blocked, avoid risking an infinite reload loop.
      return false;
    }
  } else {
    return false;
  }

  const safeUrl = getSafeRelativeUrl(options?.targetUrl);
  if (options?.reload) {
    options.reload(safeUrl);
    return true;
  }

  if (typeof window !== 'undefined' && window.location) {
    if (safeUrl) {
      window.location.assign(safeUrl);
    } else {
      window.location.reload();
    }
    return true;
  }

  return false;
}

/**
 * Global Angular ErrorHandler that transparently recovers once from stale lazy-chunk errors
 * after a new frontend deployment.
 */
@Injectable()
export class ChunkLoadErrorHandler implements ErrorHandler {
  handleError(error: unknown): void {
    if (tryRecoverFromChunkLoadError(error)) {
      return;
    }
    console.error(error);
  }
}
