import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  isDevMode,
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
        problemDetailsErrorInterceptor,
        localeAndAuthInterceptor,
        idempotencyKeyInterceptor,
        refreshTokenInterceptor,
      ]),
    ),
    provideAppInitializer(() => {
      if (!isDevMode() && typeof navigator !== 'undefined' && 'serviceWorker' in navigator && typeof window !== 'undefined' && window.location.protocol.startsWith('http')) {
        void navigator.serviceWorker.register('/sw.js', { updateViaCache: 'none' }).catch(() => undefined);
      }
      return inject(SessionCoordinator)
        .tryRestoreSession()
        .then(() => undefined);
    }),
  ],
};
