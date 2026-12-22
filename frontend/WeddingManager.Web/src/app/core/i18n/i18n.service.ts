import { DOCUMENT } from '@angular/common';
import { Injectable, Injector, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import type { AccountService } from '../account/account.service';
import type { AuthService } from '../auth/auth.service';
import {
  AppLanguage,
  DEFAULT_LANGUAGE,
  LANGUAGE_STORAGE_KEY,
  TranslationDictionary,
  TranslationKey,
  TranslationParams,
  normalizeLanguage,
  resolveBrowserLanguage,
} from './i18n.types';
import { EN_TRANSLATIONS } from './translations/en';

export interface SetLanguageOptions {
  /** When false, updates local state/cache only without calling `PUT /api/account/language`. */
  persistToAccount?: boolean;
}

/**
 * Zero-dependency signal-based runtime i18n service.
 *
 * Source of truth:
 * - Signed-in users: PostgreSQL (`Users.PreferredLanguage`) synced via `applyLanguageFromUser` and `PUT /api/account/language`.
 * - Boot cache & guests: `localStorage` (`wedpilot.lang`), then `navigator.language`, then `'en'`.
 */
@Injectable({
  providedIn: 'root',
})
export class I18nService {
  private readonly document = inject(DOCUMENT);
  private readonly injector = inject(Injector);

  private readonly cache = new Map<AppLanguage, TranslationDictionary>([['en', EN_TRANSLATIONS]]);
  private loadRequestId = 0;

  // Initialize synchronously to 'en' so isolated unit tests remain deterministic.
  private readonly languageSignal = signal<AppLanguage>(DEFAULT_LANGUAGE);
  private readonly loadingSignal = signal(false);
  private readonly dictionarySignal = signal<TranslationDictionary>(EN_TRANSLATIONS);
  private readonly lastSyncErrorSignal = signal('');

  readonly language = this.languageSignal.asReadonly();
  readonly isLoadingLanguage = this.loadingSignal.asReadonly();
  readonly activeDictionary = this.dictionarySignal.asReadonly();
  readonly lastSyncError = this.lastSyncErrorSignal.asReadonly();

  /**
   * Initializes active language from `localStorage` cache, falling back to `navigator.language`,
   * then `'en'`. Called from the root `App` component on boot.
   */
  init(): void {
    const cached = normalizeLanguage(this.readStorage());
    const browserLang =
      typeof navigator !== 'undefined' ? resolveBrowserLanguage(navigator.language) : DEFAULT_LANGUAGE;
    const initial = cached ?? browserLang;

    this.applyLocalState(initial, /* writeStorage */ cached !== null);
    void this.ensureDictionaryLoaded(initial);
  }

  /**
   * Applies the authoritative language persisted in the backend user record without issuing an API write.
   */
  applyLanguageFromUser(lang: string | null | undefined): void {
    const normalized = normalizeLanguage(lang);
    if (!normalized) {
      return;
    }

    this.lastSyncErrorSignal.set('');
    this.applyLocalState(normalized, /* writeStorage */ true);
    void this.ensureDictionaryLoaded(normalized);
  }

  /**
   * Applies a wedding/link default language only for unauthenticated visitors who have not
   * explicitly chosen a language in `localStorage`. Does not overwrite user or cached preferences.
   */
  async applyDefaultLanguageIfGuestUnset(lang: string | null | undefined): Promise<void> {
    const normalized = normalizeLanguage(lang);
    if (!normalized || this.readStorage() !== null) {
      return;
    }

    const authService = await this.resolveAuthService();
    if (authService?.isAuthenticated()) {
      return;
    }

    this.applyLocalState(normalized, /* writeStorage */ false);
    await this.ensureDictionaryLoaded(normalized);
  }

  /**
   * Optimistically switches language locally and (when authenticated and enabled) persists it to the backend.
   * Reverts local language state if the persistence request fails.
   * Returns `true` when the change succeeded (or only local storage was updated), `false` if reverted.
   */
  async setLanguage(lang: AppLanguage, options?: SetLanguageOptions): Promise<boolean> {
    const normalized = normalizeLanguage(lang) ?? DEFAULT_LANGUAGE;
    const previousLang = this.languageSignal();
    const previousDict = this.dictionarySignal();
    const previousStorage = this.readStorage();

    this.lastSyncErrorSignal.set('');
    this.applyLocalState(normalized, /* writeStorage */ true);
    await this.ensureDictionaryLoaded(normalized);

    if (options?.persistToAccount === false) {
      return true;
    }

    const authService = await this.resolveAuthService();
    const accountService = await this.resolveAccountService();
    if (!authService?.isAuthenticated() || !accountService) {
      return true;
    }

    try {
      await firstValueFrom(accountService.updateLanguage(normalized));
      return true;
    } catch {
      // Revert optimistic local change on API failure so UI matches persisted DB state.
      this.languageSignal.set(previousLang);
      this.dictionarySignal.set(previousDict);
      this.setHtmlLang(previousLang);
      if (previousStorage) {
        this.writeStorage(previousStorage);
      } else {
        this.removeStorage();
      }
      this.lastSyncErrorSignal.set(this.t('account.languageError'));
      return false;
    }
  }

  /**
   * Translates a key using the active dictionary with fallback to English and `{{param}}` interpolation.
   */
  t(key: TranslationKey, params?: TranslationParams): string {
    const template = this.dictionarySignal()[key] ?? EN_TRANSLATIONS[key] ?? key;
    if (!params) {
      return template;
    }

    return template.replace(/\{\{(\w+)\}\}/g, (_, paramName: string) => {
      const value = params[paramName];
      return value !== undefined && value !== null ? String(value) : `{{${paramName}}}`;
    });
  }

  /** Exposes a dictionary snapshot loader for lazy chunks (overridable in tests if needed). */
  protected async loadDictionaryChunk(lang: AppLanguage): Promise<TranslationDictionary> {
    switch (lang) {
      case 'pt-BR': {
        const mod = await import('./translations/pt-br');
        return mod.PT_BR_TRANSLATIONS;
      }
      case 'es': {
        const mod = await import('./translations/es');
        return mod.ES_TRANSLATIONS;
      }
      default:
        return EN_TRANSLATIONS;
    }
  }

  private applyLocalState(lang: AppLanguage, writeStorage: boolean): void {
    this.languageSignal.set(lang);
    this.setHtmlLang(lang);
    if (writeStorage) {
      this.writeStorage(lang);
    }

    const cached = this.cache.get(lang);
    if (cached) {
      this.dictionarySignal.set(cached);
    }
  }

  private async ensureDictionaryLoaded(lang: AppLanguage): Promise<void> {
    const cached = this.cache.get(lang);
    if (cached) {
      this.dictionarySignal.set(cached);
      this.loadingSignal.set(false);
      return;
    }

    const requestId = ++this.loadRequestId;
    this.loadingSignal.set(true);
    try {
      const dict = await this.loadDictionaryChunk(lang);
      this.cache.set(lang, dict);
      // Ignore stale responses if the user switched languages again while loading.
      if (requestId === this.loadRequestId && this.languageSignal() === lang) {
        this.dictionarySignal.set(dict);
      }
    } catch {
      if (requestId === this.loadRequestId) {
        this.dictionarySignal.set(EN_TRANSLATIONS);
      }
    } finally {
      if (requestId === this.loadRequestId) {
        this.loadingSignal.set(false);
      }
    }
  }

  private async resolveAuthService(): Promise<AuthService | null> {
    try {
      const mod = await import('../auth/auth.service');
      return this.injector.get(mod.AuthService, null);
    } catch {
      return null;
    }
  }

  private async resolveAccountService(): Promise<AccountService | null> {
    try {
      const mod = await import('../account/account.service');
      return this.injector.get(mod.AccountService, null);
    } catch {
      return null;
    }
  }

  private setHtmlLang(lang: AppLanguage): void {
    try {
      if (this.document?.documentElement) {
        this.document.documentElement.lang = lang;
      }
    } catch {
      // Ignore DOM errors in restricted environments.
    }
  }

  private readStorage(): string | null {
    try {
      return localStorage.getItem(LANGUAGE_STORAGE_KEY);
    } catch {
      return null;
    }
  }

  private writeStorage(value: string): void {
    try {
      localStorage.setItem(LANGUAGE_STORAGE_KEY, value);
    } catch {
      // Ignore storage errors in restricted environments.
    }
  }

  private removeStorage(): void {
    try {
      localStorage.removeItem(LANGUAGE_STORAGE_KEY);
    } catch {
      // Ignore storage errors in restricted environments.
    }
  }
}
