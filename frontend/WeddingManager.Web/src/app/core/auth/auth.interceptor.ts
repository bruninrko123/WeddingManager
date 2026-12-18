import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth.service';

/**
 * Attaches the stored JWT Bearer token to outgoing API requests and logs out on unexpected `401`s.
 *
 * TODO (Future Architecture Review): Keep this interceptor focused on authentication/401 logout.
 * A global HTTP error interceptor was intentionally deferred; revisit in a future architecture review.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const token = authService.token();

  const authReq = token
    ? req.clone({
        setHeaders: {
          Authorization: `Bearer ${token}`,
        },
      })
    : req;

  return next(authReq).pipe(
    catchError((error: unknown) => {
      // Skip 401 auto-logout on public auth/invitation-preview calls so inline errors remain visible.
      if (
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        !req.url.includes('/api/auth/login') &&
        !req.url.includes('/api/auth/register') &&
        !req.url.includes('/api/auth/forgot-password') &&
        !req.url.includes('/api/auth/reset-password') &&
        !req.url.includes('/api/invitations/preview')
      ) {
        authService.logout(true);
      }
      return throwError(() => error);
    }),
  );
};
