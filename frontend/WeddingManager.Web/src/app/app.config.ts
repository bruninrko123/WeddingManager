import { registerLocaleData } from '@angular/common';
import localeEs from '@angular/common/locales/es';
import localePt from '@angular/common/locales/pt';
import { ApplicationConfig, ErrorHandler, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withNavigationErrorHandler } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';

import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';
import {
  ChunkLoadErrorHandler,
  tryRecoverFromChunkLoadError,
} from './core/errors/chunk-load-recovery';
import { httpErrorInterceptor } from './core/errors/http-error.interceptor';

registerLocaleData(localePt, 'pt-BR');
registerLocaleData(localeEs, 'es');

/** Root Angular application configuration: registers routing, JWT auth, and global HTTP error interception. */
export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    { provide: ErrorHandler, useClass: ChunkLoadErrorHandler },
    provideRouter(
      routes,
      withNavigationErrorHandler((error) => {
        tryRecoverFromChunkLoadError(error.error, { targetUrl: error.url });
      }),
    ),
    // Attach the JWT bearer token/401 logout first, then run cross-cutting 5xx/403/network error handling.
    provideHttpClient(withInterceptors([authInterceptor, httpErrorInterceptor])),
  ],
};
