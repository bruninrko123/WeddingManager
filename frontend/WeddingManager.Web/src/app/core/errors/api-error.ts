import { HttpErrorResponse } from '@angular/common/http';

/**
 * TODO (Future Architecture Review):
 * A global Angular HTTP error interceptor was intentionally deferred in this phase.
 * Revisit whether cross-cutting 5xx/403/network toast notifications or centralized
 * telemetry correlation should move into a dedicated HTTP error interceptor while keeping
 * `authInterceptor` strictly scoped to JWT attachment and 401 session handling.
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
