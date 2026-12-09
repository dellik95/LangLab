import { HttpErrorResponse, HttpHandlerFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { API_ROUTES, DEFAULT_LOCALES, HTTP_HEADERS, HTTP_METHODS, HttpStatus, STORAGE_KEYS } from '../constants/app.constants';
import { SessionCoordinator } from '../session/session-coordinator.service';
import { SessionStore } from '../session/session.store';
import { API_BASE_URL, buildApiUrl } from './api-config';
import { isApiError, normalizeHttpError } from './api-error.model';

const AUTH_SKIP_REFRESH_PATHS: readonly string[] = [
  API_ROUTES.authLogin,
  API_ROUTES.authRefresh,
  API_ROUTES.authLogout,
  API_ROUTES.authRegister,
];

export function localeAndAuthInterceptor(req: HttpRequest<unknown>, next: HttpHandlerFn) {
  const sessionStore = inject(SessionStore);
  const apiBaseUrl = inject(API_BASE_URL);
  const locale = readStoredLocale();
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
  const router = inject(Router);
  const isSkipped = AUTH_SKIP_REFRESH_PATHS.some((path) => req.url.includes(path));

  return next(req).pipe(
    catchError((error: unknown) => {
      const status =
        error instanceof HttpErrorResponse
          ? error.status
          : isApiError(error)
            ? error.status
            : null;
      if (isSkipped || status !== HttpStatus.Unauthorized) {
        return throwError(() => error);
      }

      return coordinator.refreshSingleFlight().pipe(
        switchMap((session) =>
          next(
            req.clone({
              setHeaders: {
                [HTTP_HEADERS.authorization]: `Bearer ${session.accessToken}`,
              },
            }),
          ),
        ),
        catchError((refreshErr) => {
          const returnUrl = router.url && !router.url.startsWith('/auth/') ? router.url : undefined;
          void router.navigate(['/auth/login'], {
            queryParams: returnUrl ? { returnUrl } : undefined,
          });
          return throwError(() => refreshErr);
        }),
      );
    }),
  );
}

export function problemDetailsErrorInterceptor(req: HttpRequest<unknown>, next: HttpHandlerFn) {
  return next(req).pipe(catchError((error) => throwError(() => normalizeHttpError(error))));
}

function readStoredLocale(): string {
  if (typeof globalThis.localStorage === 'undefined') {
    return DEFAULT_LOCALES.defaultUi;
  }

  const stored = globalThis.localStorage.getItem(STORAGE_KEYS.uiLocale);
  return stored === DEFAULT_LOCALES.en ? DEFAULT_LOCALES.en : DEFAULT_LOCALES.uk;
}
