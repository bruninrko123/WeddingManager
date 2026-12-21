import type { EN_TRANSLATIONS } from './translations/en';

export type AppLanguage = 'en' | 'pt-BR' | 'es';

export const DEFAULT_LANGUAGE: AppLanguage = 'en';
export const LANGUAGE_STORAGE_KEY = 'wedpilot.lang';

export interface LanguageOption {
  code: AppLanguage;
  label: string;
  shortLabel: string;
  nativeLabel: string;
}

export const SUPPORTED_LANGUAGES: readonly LanguageOption[] = [
  { code: 'en', label: 'English', shortLabel: 'EN', nativeLabel: 'English' },
  { code: 'pt-BR', label: 'Portuguese (Brazil)', shortLabel: 'PT', nativeLabel: 'Português (Brasil)' },
  { code: 'es', label: 'Spanish', shortLabel: 'ES', nativeLabel: 'Español' },
];

export type TranslationKey = keyof typeof EN_TRANSLATIONS;
export type TranslationDictionary = Record<TranslationKey, string>;
export type TranslationParams = Record<string, string | number>;

/**
 * Normalizes a persisted or API language tag into a supported `AppLanguage`,
 * returning `null` if the value is empty or unsupported.
 */
export function normalizeLanguage(value: string | null | undefined): AppLanguage | null {
  if (!value) {
    return null;
  }

  const normalized = value.trim().toLowerCase();
  if (normalized === 'en' || normalized.startsWith('en-')) {
    return 'en';
  }
  if (normalized === 'pt' || normalized === 'pt-br') {
    return 'pt-BR';
  }
  if (normalized === 'es' || normalized.startsWith('es-')) {
    return 'es';
  }
  return null;
}

/**
 * Resolves a browser `navigator.language` string to a supported `AppLanguage`.
 * Maps any `pt*` locale (including `pt`, `pt-BR`, `pt-PT`) to `pt-BR`.
 */
export function resolveBrowserLanguage(browserLang: string | null | undefined): AppLanguage {
  if (!browserLang) {
    return DEFAULT_LANGUAGE;
  }

  const normalized = browserLang.trim().toLowerCase();
  if (normalized === 'pt' || normalized.startsWith('pt-')) {
    return 'pt-BR';
  }
  if (normalized === 'es' || normalized.startsWith('es-')) {
    return 'es';
  }
  return DEFAULT_LANGUAGE;
}
