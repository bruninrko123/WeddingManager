import { describe, expect, it, vi } from 'vitest';
import {
  CHUNK_RELOAD_STORAGE_KEY,
  isChunkLoadError,
  tryRecoverFromChunkLoadError,
} from './chunk-load-recovery';

function createMemoryStorage(): Storage {
  const data = new Map<string, string>();
  return {
    get length() {
      return data.size;
    },
    clear: () => data.clear(),
    getItem: (key: string) => data.get(key) ?? null,
    key: (index: number) => Array.from(data.keys())[index] ?? null,
    removeItem: (key: string) => {
      data.delete(key);
    },
    setItem: (key: string, value: string) => {
      data.set(key, value);
    },
  };
}

describe('chunk-load-recovery', () => {
  it('detects dynamic import and chunk load errors including nested rejection/cause wrappers', () => {
    expect(
      isChunkLoadError(new TypeError('Failed to fetch dynamically imported module: https://app/chunk-ABC.js')),
    ).toBe(true);
    expect(isChunkLoadError({ name: 'ChunkLoadError', message: 'Loading chunk 12 failed.' })).toBe(
      true,
    );
    expect(
      isChunkLoadError({
        rejection: new TypeError('Importing a module script failed.'),
      }),
    ).toBe(true);
    expect(isChunkLoadError(new Error('Network timeout'))).toBe(false);
    expect(isChunkLoadError(null)).toBe(false);
  });

  it('reloads once with a safe relative targetUrl and prevents infinite loops within cooldown', () => {
    const storage = createMemoryStorage();
    const reload = vi.fn();

    const first = tryRecoverFromChunkLoadError(
      new TypeError('Failed to fetch dynamically imported module: /chunk-1.js'),
      { storage, reload, targetUrl: '/weddings/123/gallery', now: () => 1_000 },
    );
    expect(first).toBe(true);
    expect(reload).toHaveBeenCalledTimes(1);
    expect(reload).toHaveBeenCalledWith('/weddings/123/gallery');
    expect(storage.getItem(CHUNK_RELOAD_STORAGE_KEY)).toBe('1000');

    // Within 15s cooldown -> suppressed
    const second = tryRecoverFromChunkLoadError(
      new TypeError('Failed to fetch dynamically imported module: /chunk-1.js'),
      { storage, reload, targetUrl: '/weddings/123/gallery', now: () => 5_000 },
    );
    expect(second).toBe(false);
    expect(reload).toHaveBeenCalledTimes(1);

    // After cooldown expires -> allowed again
    const third = tryRecoverFromChunkLoadError(
      new TypeError('Failed to fetch dynamically imported module: /chunk-2.js'),
      { storage, reload, targetUrl: 'https://evil.example/phish', now: () => 20_000 },
    );
    expect(third).toBe(true);
    expect(reload).toHaveBeenCalledTimes(2);
    expect(reload).toHaveBeenLastCalledWith(undefined);
  });

  it('ignores non-chunk errors and does not touch storage', () => {
    const storage = createMemoryStorage();
    const reload = vi.fn();

    const handled = tryRecoverFromChunkLoadError(new Error('Validation error'), {
      storage,
      reload,
      now: () => 1_000,
    });
    expect(handled).toBe(false);
    expect(reload).not.toHaveBeenCalled();
    expect(storage.getItem(CHUNK_RELOAD_STORAGE_KEY)).toBeNull();
  });
});
