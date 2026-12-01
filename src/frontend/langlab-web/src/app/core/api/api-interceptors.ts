import { HttpHandlerFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { DEFAULT_LOCALES, HTTP_HEADERS, HTTP_METHODS, STORAGE_KEYS } from '../constants/app.constants';
import { SessionStore } from '../session/session.store';
import { normalizeHttpError } from './api-error.model';

export function localeAndAuthInterceptor(req: HttpRequest<unknown>, next: HttpHandlerFn) {
  const sessionStore = inject(SessionStore);
  const locale = readStoredLocale();
  const headers: Record<string, string> = {
    [HTTP_HEADERS.acceptLanguage]: locale,
  };

  const token = sessionStore.accessToken();
  if (token && !req.headers.has(HTTP_HEADERS.authorization)) {
    headers[HTTP_HEADERS.authorization] = `Bearer ${token}`;
  }

  return next(req.clone({ setHeaders: headers }));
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
