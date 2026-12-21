import { registerLocaleData } from '@angular/common';
import localeEs from '@angular/common/locales/es';
import localePt from '@angular/common/locales/pt';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';

import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';
import { httpErrorInterceptor } from './core/errors/http-error.interceptor';

registerLocaleData(localePt, 'pt-BR');
registerLocaleData(localeEs, 'es');

/** Root Angular application configuration: registers routing, JWT auth, and global HTTP error interception. */
export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    // Attach the JWT bearer token/401 logout first, then run cross-cutting 5xx/403/network error handling.
    provideHttpClient(withInterceptors([authInterceptor, httpErrorInterceptor])),
  ],
};
