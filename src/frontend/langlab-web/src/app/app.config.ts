import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import {
  idempotencyKeyInterceptor,
  localeAndAuthInterceptor,
  problemDetailsErrorInterceptor,
  refreshTokenInterceptor,
} from './core/api/api-interceptors';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(
      withInterceptors([
        localeAndAuthInterceptor,
        idempotencyKeyInterceptor,
        refreshTokenInterceptor,
        problemDetailsErrorInterceptor,
      ]),
    ),
  ],
};
