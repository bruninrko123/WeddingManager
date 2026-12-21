import { HttpContextToken, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { I18nService } from '../i18n/i18n.service';
import { extractApiError, localizeParsedApiError } from './api-error';
import { ErrorNotificationService } from './error-notification.service';

/**
 * Opt-out token for callers that handle 5xx/403/network failures exclusively inline or silently.
 */
export const SKIP_GLOBAL_ERROR_TOAST = new HttpContextToken<boolean>(() => false);

/**
 * Cross-cutting HTTP error interceptor for 5xx, 403, and network (status 0) errors.
 * Logs structured telemetry (without request/response bodies or headers) and shows a safe global
 * toast notification unless suppressed, while always rethrowing the original error for component
 * loading-state cleanup and inline handling.
 */
export const httpErrorInterceptor: HttpInterceptorFn = (req, next) => {
  const notificationService = inject(ErrorNotificationService);
  const i18n = inject(I18nService);

  return next(req).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse) {
        const status = typeof error.status === 'number' ? error.status : undefined;
        const isNetworkError = status === 0;
        const isForbiddenError = status === 403;
        const isServerError = status !== undefined && status >= 500;

        if (isNetworkError || isForbiddenError || isServerError) {
          const fallbackKey = isNetworkError
            ? 'errors.network'
            : isForbiddenError
              ? 'errors.forbidden'
              : 'errors.server';

          const parsed = extractApiError(error, i18n.t(fallbackKey));
          const localizedMessage = localizeParsedApiError(
            parsed,
            (key, params) => i18n.t(key, params),
            i18n.language(),
            fallbackKey,
          );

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
            notificationService.notify({ ...parsed, message: localizedMessage });
          }
        }
      }

      return throwError(() => error);
    }),
  );
};
