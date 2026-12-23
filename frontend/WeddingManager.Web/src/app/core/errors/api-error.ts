import { HttpErrorResponse } from '@angular/common/http';
import type { I18nService } from '../i18n/i18n.service';
import type { AppLanguage, TranslationKey, TranslationParams } from '../i18n/i18n.types';

/**
 * Shared API error parser used by both UI components (inline 4xx/validation banners)
 * and `httpErrorInterceptor` (global 5xx/403/network telemetry and toast notifications).
 * See `docs/ADR_ANGULAR_HTTP_ERROR_INTERCEPTOR.md`.
 */

export interface ParsedApiError {
  message: string;
  errorCode?: string;
  errorId?: string;
  traceId?: string;
  status?: number;
  isServerError: boolean;
  validationErrors?: Record<string, string[]>;
}

interface ProblemDetailsPayload {
  title?: unknown;
  detail?: unknown;
  status?: unknown;
  errorCode?: unknown;
  errorId?: unknown;
  traceId?: unknown;
  errors?: unknown;
}

function readOptionalString(value: unknown): string | undefined {
  return typeof value === 'string' && value.trim().length > 0 ? value.trim() : undefined;
}

function readValidationErrors(value: unknown): Record<string, string[]> | undefined {
  if (!value || typeof value !== 'object' || Array.isArray(value)) {
    return undefined;
  }

  const parsed: Record<string, string[]> = {};
  for (const [field, rawMessages] of Object.entries(value)) {
    if (!Array.isArray(rawMessages)) {
      continue;
    }

    const messages = rawMessages
      .filter((item): item is string => typeof item === 'string' && item.trim().length > 0)
      .map((item) => item.trim());

    if (messages.length > 0) {
      parsed[field] = messages;
    }
  }

  return Object.keys(parsed).length > 0 ? parsed : undefined;
}

function flattenValidationErrors(validationErrors: Record<string, string[]>): string | undefined {
  const uniqueMessages = new Set<string>();
  for (const messages of Object.values(validationErrors)) {
    for (const msg of messages) {
      uniqueMessages.add(msg);
    }
  }

  if (uniqueMessages.size === 0) {
    return undefined;
  }

  return Array.from(uniqueMessages).join(' ');
}

function tryParseJsonString(raw: string): ProblemDetailsPayload | undefined {
  const trimmed = raw.trim();
  if (!trimmed.startsWith('{')) {
    return undefined;
  }

  try {
    const parsed: unknown = JSON.parse(trimmed);
    return parsed && typeof parsed === 'object' && !Array.isArray(parsed)
      ? (parsed as ProblemDetailsPayload)
      : undefined;
  } catch {
    return undefined;
  }
}

/**
 * Extracts a structured error summary from RFC 9457 ProblemDetails, ValidationProblemDetails,
 * legacy plain-text error responses, or unexpected/network HTTP failures.
 */
export function extractApiError(err: unknown, fallback: string): ParsedApiError {
  if (!(err instanceof HttpErrorResponse)) {
    return {
      message: fallback,
      isServerError: false,
    };
  }

  const status = typeof err.status === 'number' ? err.status : undefined;
  if (status === 0) {
    return {
      message: fallback,
      status: 0,
      isServerError: false,
    };
  }

  let payload: ProblemDetailsPayload | undefined;
  if (err.error && typeof err.error === 'object' && !Array.isArray(err.error)) {
    payload = err.error as ProblemDetailsPayload;
  } else if (typeof err.error === 'string') {
    payload = tryParseJsonString(err.error);
  }

  const errorCode = readOptionalString(payload?.errorCode);
  const errorId = readOptionalString(payload?.errorId);
  const traceId = readOptionalString(payload?.traceId);
  const effectiveStatus =
    typeof payload?.status === 'number' && payload.status > 0 ? payload.status : status;

  if (effectiveStatus !== undefined && effectiveStatus >= 500) {
    return {
      message: errorId ? `${fallback} Reference: ${errorId}` : fallback,
      errorCode,
      errorId,
      traceId,
      status: effectiveStatus,
      isServerError: true,
    };
  }

  const validationErrors = readValidationErrors(payload?.errors);
  if (validationErrors) {
    const validationSummary =
      flattenValidationErrors(validationErrors) ??
      readOptionalString(payload?.detail) ??
      readOptionalString(payload?.title) ??
      fallback;

    return {
      message: validationSummary,
      errorCode,
      errorId,
      traceId,
      status: effectiveStatus,
      isServerError: false,
      validationErrors,
    };
  }

  const detail = readOptionalString(payload?.detail);
  if (detail) {
    return {
      message: detail,
      errorCode,
      errorId,
      traceId,
      status: effectiveStatus,
      isServerError: false,
    };
  }

  const title = readOptionalString(payload?.title);
  if (title) {
    return {
      message: title,
      errorCode,
      errorId,
      traceId,
      status: effectiveStatus,
      isServerError: false,
    };
  }

  if (typeof err.error === 'string' && !payload && err.error.trim().length > 0) {
    return {
      message: err.error.trim(),
      status: effectiveStatus,
      isServerError: false,
    };
  }

  return {
    message: fallback,
    errorCode,
    errorId,
    traceId,
    status: effectiveStatus,
    isServerError: false,
  };
}

/**
 * Convenience wrapper returning only the user-safe display message for an API error.
 */
export function extractApiErrorMessage(err: unknown, fallback: string): string {
  return extractApiError(err, fallback).message;
}

const LOCALIZED_ERROR_CODE_KEYS: Record<string, TranslationKey> = {
  already_member: 'errors.codes.already_member',
  request_already_pending: 'errors.codes.request_already_pending',
  share_link_inactive: 'errors.codes.share_link_inactive',
  storage_unavailable: 'errors.codes.storage_unavailable',
  database_unavailable: 'errors.codes.database_unavailable',
  email_delivery_failed: 'errors.codes.email_delivery_failed',
  internal_server_error: 'errors.codes.internal_server_error',
  forbidden: 'errors.codes.forbidden',
  unauthorized: 'errors.codes.unauthorized',
  conflict: 'errors.codes.conflict',
  validation_error: 'errors.codes.validation_error',
  resource_not_found: 'errors.codes.resource_not_found',
  confirm_link_not_found: 'errors.codes.confirm_link_not_found',
  confirmations_closed: 'errors.codes.confirmations_closed',
  confirm_deadline_passed: 'errors.codes.confirm_deadline_passed',
  confirm_edits_disabled: 'errors.codes.confirm_edits_disabled',
  custom_field_key_conflict: 'errors.codes.custom_field_key_conflict',
  rate_limit_exceeded: 'errors.codes.rate_limit_exceeded',
};

const SPECIFIC_ERROR_CODE_KEYS = new Set([
  'already_member',
  'request_already_pending',
  'share_link_inactive',
  'storage_unavailable',
  'database_unavailable',
  'email_delivery_failed',
  'internal_server_error',
  'confirm_link_not_found',
  'confirmations_closed',
  'confirm_deadline_passed',
  'confirm_edits_disabled',
  'custom_field_key_conflict',
  'rate_limit_exceeded',
]);

/**
 * Localizes a parsed API error while keeping server `detail` messages intact for English
 * and unmapped generic codes.
 */
export function localizeParsedApiError(
  parsed: ParsedApiError,
  translate: (key: TranslationKey, params?: TranslationParams) => string,
  lang: AppLanguage,
  fallbackKey: TranslationKey = 'errors.server',
): string {
  if (parsed.status === 0) {
    return translate('errors.network');
  }

  if (parsed.isServerError) {
    const codeKey = parsed.errorCode ? LOCALIZED_ERROR_CODE_KEYS[parsed.errorCode] : undefined;
    const base = translate(codeKey ?? fallbackKey);
    return parsed.errorId
      ? `${base} ${translate('errors.reference', { errorId: parsed.errorId })}`
      : base;
  }

  if (parsed.errorCode && SPECIFIC_ERROR_CODE_KEYS.has(parsed.errorCode)) {
    return translate(LOCALIZED_ERROR_CODE_KEYS[parsed.errorCode]);
  }

  if (lang !== 'en' && parsed.errorCode && LOCALIZED_ERROR_CODE_KEYS[parsed.errorCode]) {
    return translate(LOCALIZED_ERROR_CODE_KEYS[parsed.errorCode]);
  }

  return parsed.message;
}

/**
 * Parses and localizes an API error using the active `I18nService` language.
 */
export function extractLocalizedApiErrorMessage(
  err: unknown,
  i18n: I18nService,
  fallbackKey: TranslationKey,
): string {
  const fallback = i18n.t(fallbackKey);
  const parsed = extractApiError(err, fallback);
  return localizeParsedApiError(
    parsed,
    (key, params) => i18n.t(key, params),
    i18n.language(),
    fallbackKey,
  );
}
