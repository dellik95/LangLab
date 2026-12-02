import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import {
  idempotencyKeyInterceptor,
  localeAndAuthInterceptor,
  problemDetailsErrorInterceptor,
  refreshTokenInterceptor,
} from './core/api/api-interceptors';
import { SessionCoordinator } from './core/session/session-coordinator.service';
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
    provideAppInitializer(() =>
      inject(SessionCoordinator)
        .tryRestoreSession()
        .then(() => undefined),
    ),
  ],
};
