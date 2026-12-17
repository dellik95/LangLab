import { HttpHandlerFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { SESSION_API_ROUTES, HTTP_HEADERS, HTTP_METHODS, HttpStatus } from '../constants/app.constants';
import { I18nStore } from '../i18n/i18n.store';
import { SessionCoordinator } from '../session/session-coordinator.service';
import { SessionStore } from '../session/session.store';
import { API_BASE_URL, buildApiUrl } from './api-config';
import { normalizeHttpError } from './api-error.model';

const AUTH_SKIP_REFRESH_PATHS: readonly string[] = [
  SESSION_API_ROUTES.authLogin,
  SESSION_API_ROUTES.authRefresh,
  SESSION_API_ROUTES.authLogout,
  SESSION_API_ROUTES.authRegister,
];

export function localeAndAuthInterceptor(req: HttpRequest<unknown>, next: HttpHandlerFn) {
  const sessionStore = inject(SessionStore);
  const i18n = inject(I18nStore);
  const apiBaseUrl = inject(API_BASE_URL);
  const locale = i18n.locale();
  const headers: Record<string, string> = {
    [HTTP_HEADERS.acceptLanguage]: locale,
  };

  const token = sessionStore.accessToken();
  if (token && !req.headers.has(HTTP_HEADERS.authorization)) {
    headers[HTTP_HEADERS.authorization] = `Bearer ${token}`;
  }

  const shouldPrefixBase =
    apiBaseUrl.length > 0 &&
    (req.url.startsWith('/api/') || req.url.startsWith('/health/'));

  return next(
    req.clone({
      url: shouldPrefixBase ? buildApiUrl(apiBaseUrl, req.url) : req.url,
      setHeaders: headers,
    }),
  );
}

export function idempotencyKeyInterceptor(req: HttpRequest<unknown>, next: HttpHandlerFn) {
  if (req.method !== HTTP_METHODS.post || req.headers.has(HTTP_HEADERS.idempotencyKey)) {
    return next(req);
  }

  const key =
    typeof crypto !== 'undefined' && 'randomUUID' in crypto
      ? crypto.randomUUID()
      : `${Date.now()}-${Math.random().toString(36).slice(2)}`;

  return next(req.clone({ setHeaders: { [HTTP_HEADERS.idempotencyKey]: key } }));
}

export function refreshTokenInterceptor(req: HttpRequest<unknown>, next: HttpHandlerFn) {
  const coordinator = inject(SessionCoordinator);
  const store = inject(SessionStore);
  const generation = store.sessionGeneration();
  const isSkipped = AUTH_SKIP_REFRESH_PATHS.some((path) => req.url.includes(path));

  return next(req).pipe(
    catchError((error: unknown) => {
      if (isSkipped || generation !== store.sessionGeneration() ||
          normalizeHttpError(error).status !== HttpStatus.Unauthorized) {
        return throwError(() => error);
      }

      return coordinator.refreshSingleFlight().pipe(
        switchMap(({ accessToken }) =>
          next(req.clone({ setHeaders: { [HTTP_HEADERS.authorization]: `Bearer ${accessToken}` } })).pipe(
            catchError((operationError: unknown) => {
              if (normalizeHttpError(operationError).status === HttpStatus.Unauthorized) {
                coordinator.expireSession(accessToken);
              }
              return throwError(() => operationError);
            }),
          ),
        ),
      );
    }),
  );
}

export function problemDetailsErrorInterceptor(req: HttpRequest<unknown>, next: HttpHandlerFn) {
  return next(req).pipe(catchError((error) => throwError(() => normalizeHttpError(error))));
}
