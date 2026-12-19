import { HttpContextToken, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { extractApiError } from './api-error';
import { ErrorNotificationService } from './error-notification.service';

/**
 * Opt-out token for callers that handle 5xx/403/network failures exclusively inline or silently.
 */
export const SKIP_GLOBAL_ERROR_TOAST = new HttpContextToken<boolean>(() => false);

const NETWORK_FALLBACK = 'Unable to reach the server. Please check your connection and try again.';
const FORBIDDEN_FALLBACK = 'You do not have permission to perform this action.';
const SERVER_FALLBACK = 'Something went wrong on our side. Please try again.';

/**
 * Cross-cutting HTTP error interceptor for 5xx, 403, and network (status 0) errors.
 * Logs structured telemetry (without request/response bodies or headers) and shows a safe global
 * toast notification unless suppressed, while always rethrowing the original error for component
 * loading-state cleanup and inline handling.
 */
export const httpErrorInterceptor: HttpInterceptorFn = (req, next) => {
  const notificationService = inject(ErrorNotificationService);

  return next(req).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse) {
        const status = typeof error.status === 'number' ? error.status : undefined;
        const isNetworkError = status === 0;
        const isForbiddenError = status === 403;
        const isServerError = status !== undefined && status >= 500;

        if (isNetworkError || isForbiddenError || isServerError) {
          const fallback = isNetworkError
            ? NETWORK_FALLBACK
            : isForbiddenError
              ? FORBIDDEN_FALLBACK
              : SERVER_FALLBACK;

          const parsed = extractApiError(error, fallback);

          console.error('[WedPilot API Error]', {
            method: req.method,
            url: req.url,
            status: parsed.status,
            errorCode: parsed.errorCode,
            errorId: parsed.errorId,
            traceId: parsed.traceId,
          });

          const suppressToast =
            req.context.get(SKIP_GLOBAL_ERROR_TOAST) || req.responseType === 'blob';

          if (!suppressToast) {
            notificationService.notify(parsed);
          }
        }
      }

      return throwError(() => error);
    }),
  );
};
