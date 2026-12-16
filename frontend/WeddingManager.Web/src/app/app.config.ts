import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';

import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';

/** Root Angular application configuration: registers routing and HTTP auth interception. */
export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    // Attach the JWT bearer token and handle 401 session expiry on every HttpClient request.
    provideHttpClient(withInterceptors([authInterceptor])),
  ],
};
