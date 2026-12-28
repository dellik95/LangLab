import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  isDevMode,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter, TitleStrategy, withComponentInputBinding } from '@angular/router';
import { httpActivityInterceptor } from './core/api/http-activity.interceptor';
import {
  idempotencyKeyInterceptor,
  localeAndAuthInterceptor,
  problemDetailsErrorInterceptor,
  refreshTokenInterceptor,
} from './core/api/api-interceptors';
import { LangLabTitleStrategy } from './core/seo/route-title.strategy';
import { SessionCoordinator } from './core/session/session-coordinator.service';
import { I18nStore } from './core/i18n/i18n.store';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    { provide: TitleStrategy, useClass: LangLabTitleStrategy },
    provideHttpClient(
      withInterceptors([
        httpActivityInterceptor,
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
      const i18n = inject(I18nStore);
      const session = inject(SessionCoordinator);
      void i18n.ready();
      return session.tryRestoreSession().then(() => i18n.ready());
    }),
  ],
};
