import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { environment } from '../../../environments/environment';
import { AccountService } from '../account/account.service';
import { AuthService } from '../auth/auth.service';
import { I18nService } from './i18n.service';
import { LANGUAGE_STORAGE_KEY } from './i18n.types';
import { EN_TRANSLATIONS } from './translations/en';
import { ES_TRANSLATIONS } from './translations/es';
import { PT_BR_TRANSLATIONS } from './translations/pt-br';

function extractPlaceholders(value: string): string[] {
  const matches = value.matchAll(/\{\{(\w+)\}\}/g);
  return Array.from(matches, (m) => m[1]).sort();
}

describe('I18nService', () => {
  let service: I18nService;
  let httpMock: HttpTestingController;
  let authService: AuthService;

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.lang = 'en';
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    service = TestBed.inject(I18nService);
    httpMock = TestBed.inject(HttpTestingController);
    authService = TestBed.inject(AuthService);
    // Ensure AccountService is instantiated so dynamic import resolution finds it consistently.
    TestBed.inject(AccountService);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
    vi.restoreAllMocks();
  });

  it('maintains 100% key parity, non-empty values, and matching placeholders across en, pt-BR, and es', () => {
    const enKeys = Object.keys(EN_TRANSLATIONS).sort();
    const ptKeys = Object.keys(PT_BR_TRANSLATIONS).sort();
    const esKeys = Object.keys(ES_TRANSLATIONS).sort();

    expect(ptKeys).toEqual(enKeys);
    expect(esKeys).toEqual(enKeys);

    for (const key of enKeys as (keyof typeof EN_TRANSLATIONS)[]) {
      const enVal = EN_TRANSLATIONS[key];
      const ptVal = PT_BR_TRANSLATIONS[key];
      const esVal = ES_TRANSLATIONS[key];

      expect(enVal.trim().length, `en:${key}`).toBeGreaterThan(0);
      expect(ptVal.trim().length, `pt-BR:${key}`).toBeGreaterThan(0);
      expect(esVal.trim().length, `es:${key}`).toBeGreaterThan(0);

      const enPlaceholders = extractPlaceholders(enVal);
      expect(extractPlaceholders(ptVal), `pt-BR placeholders:${key}`).toEqual(enPlaceholders);
      expect(extractPlaceholders(esVal), `es placeholders:${key}`).toEqual(enPlaceholders);
    }
  });

  it('contains zero occurrences of the "RSVP" acronym across en, pt-BR, and es translations', () => {
    const dictionaries = [
      ['en', EN_TRANSLATIONS],
      ['pt-BR', PT_BR_TRANSLATIONS],
      ['es', ES_TRANSLATIONS],
    ] as const;

    for (const [lang, dict] of dictionaries) {
      for (const [key, value] of Object.entries(dict)) {
        expect(value.toLowerCase(), `${lang}:${key}`).not.toContain('rsvp');
      }
    }
  });

  it('interpolates {{param}} placeholders and preserves unknown placeholders', () => {
    expect(service.t('overview.progressTitle', { completed: 3, total: 8 })).toBe(
      '3 of 8 tasks completed',
    );
    expect(service.t('hub.myAccountUser', { name: 'Ana' })).toBe('My account · Ana');
    expect(service.t('hub.myAccountUser', {})).toBe('My account · {{name}}');
  });

  it('resolves language with priority DB > localStorage > navigator.language > en', () => {
    vi.spyOn(navigator, 'language', 'get').mockReturnValue('es-ES');
    service.init();
    expect(service.language()).toBe('es');
    expect(document.documentElement.lang).toBe('es');

    localStorage.setItem(LANGUAGE_STORAGE_KEY, 'pt-BR');
    service.init();
    expect(service.language()).toBe('pt-BR');
    expect(document.documentElement.lang).toBe('pt-BR');

    service.applyLanguageFromUser('en');
    expect(service.language()).toBe('en');
    expect(localStorage.getItem(LANGUAGE_STORAGE_KEY)).toBe('en');
    expect(document.documentElement.lang).toBe('en');
  });

  it('optimistically switches language, persists via AccountService when authenticated, and reverts on error', async () => {
    authService.updateSession({
      token: 'jwt-token',
      user: {
        id: 'u-1',
        name: 'Bruno',
        email: 'bruno@example.com',
        preferredLanguage: 'en',
      },
    });

    const okPromise = service.setLanguage('pt-BR');
    const req1 = await waitForRequest(httpMock, `${environment.apiUrl}/api/account/language`);
    expect(req1.request.method).toBe('PUT');
    expect(req1.request.body).toEqual({ preferredLanguage: 'pt-BR' });
    expect(service.language()).toBe('pt-BR');
    expect(localStorage.getItem(LANGUAGE_STORAGE_KEY)).toBe('pt-BR');
    req1.flush({
      id: 'u-1',
      name: 'Bruno',
      email: 'bruno@example.com',
      preferredLanguage: 'pt-BR',
    });
    expect(await okPromise).toBe(true);
    expect(authService.currentUser()?.preferredLanguage).toBe('pt-BR');

    // Simulate backend failure -> must revert to pt-BR
    const failPromise = service.setLanguage('es');
    const req2 = await waitForRequest(httpMock, `${environment.apiUrl}/api/account/language`);
    expect(service.language()).toBe('es');
    req2.flush({ detail: 'Server error' }, { status: 500, statusText: 'Internal Server Error' });

    expect(await failPromise).toBe(false);
    expect(service.language()).toBe('pt-BR');
    expect(localStorage.getItem(LANGUAGE_STORAGE_KEY)).toBe('pt-BR');
    expect(document.documentElement.lang).toBe('pt-BR');
  });

  it('applies wedding default language only for unauthenticated guests without a saved preference', async () => {
    // Fresh guest without wedpilot.lang -> applies locally without persisting to localStorage
    await service.applyDefaultLanguageIfGuestUnset('pt-BR');
    expect(service.language()).toBe('pt-BR');
    expect(document.documentElement.lang).toBe('pt-BR');
    expect(localStorage.getItem(LANGUAGE_STORAGE_KEY)).toBeNull();

    // Returning guest with saved wedpilot.lang -> ignored
    localStorage.setItem(LANGUAGE_STORAGE_KEY, 'es');
    service.init();
    await service.applyDefaultLanguageIfGuestUnset('en');
    expect(service.language()).toBe('es');
    expect(localStorage.getItem(LANGUAGE_STORAGE_KEY)).toBe('es');

    // Authenticated user without localStorage -> ignored
    localStorage.clear();
    service.applyLanguageFromUser('en');
    localStorage.clear();
    authService.updateSession({
      token: 'jwt-token',
      user: {
        id: 'u-2',
        name: 'Maria',
        email: 'maria@example.com',
        preferredLanguage: 'en',
      },
    });
    await service.applyDefaultLanguageIfGuestUnset('pt-BR');
    expect(service.language()).toBe('en');
  });
});

async function waitForRequest(httpMock: HttpTestingController, url: string) {
  for (let i = 0; i < 25; i++) {
    const matches = httpMock.match(url);
    if (matches.length > 0) {
      return matches[0];
    }
    await new Promise((resolve) => setTimeout(resolve, 10));
  }
  throw new Error(`Timed out waiting for HTTP request to ${url}`);
}
