import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';
import { I18nStore } from '../i18n/i18n.store';
import { OfflineSessionCache } from '../offline/offline-session-cache';
import { SessionStore } from '../session/session.store';
import { extractApiError, isApiError } from './api-error.model';
import {
  idempotencyKeyInterceptor,
  localeAndAuthInterceptor,
  problemDetailsErrorInterceptor,
  refreshTokenInterceptor,
} from './api-interceptors';

describe('HTTP Interceptors & ApiError extraction', () => {
  const user = {
    id: 'student', email: 'test@example.com', displayName: 'Student', roles: ['Student'],
    activeTargetLanguage: 'es', uiLocale: 'uk', onboardingCompleted: true, planCode: 'pro', entitlements: { 'mobile.offline': true },
  };
  const unauthorized = { status: 401, statusText: 'Unauthorized' };
  const unavailable = { status: 503, statusText: 'Service Unavailable' };

  function setup() {
    const clear = vi.fn().mockResolvedValue(undefined);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([
          problemDetailsErrorInterceptor,
          localeAndAuthInterceptor,
          idempotencyKeyInterceptor,
          refreshTokenInterceptor,
        ])),
        provideHttpClientTesting(),
        { provide: OfflineSessionCache, useValue: {
          clearAllPrivateData: clear, saveOfflineSessionSnapshot: vi.fn(), hydrateIndex: vi.fn(),
        } },
        { provide: I18nStore, useValue: { locale: () => 'uk', setLocale: vi.fn() } },
      ],
    });

    const store = TestBed.inject(SessionStore);
    store.setSession({ user, accessToken: 'expired', expiresAtUtc: '' });
    const http = TestBed.inject(HttpClient);
    const requests = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/app/courses');
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const error = vi.fn();
    const next = vi.fn();

    function send(path: string) {
      http.post(path, {}).subscribe({ next, error });
      const first = requests.expectOne(path);
      expect(first.request.headers.get('Authorization')).toBe('Bearer expired');
      first.flush({}, unauthorized);
      return first.request.headers;
    }

    return { send, requests, store, clear, navigate, error, next };
  }

  it('shares one refresh and preserves each original POST on replay, including a failed operation', () => {
    const { send, requests, navigate, store, clear, error, next } = setup();
    const first = send('/api/one');
    const second = send('/api/two');
    requests.expectOne('/api/auth/refresh').flush({ user, accessToken: 'new' });
    const one = requests.expectOne('/api/one');
    const two = requests.expectOne('/api/two');
    for (const [headers, replay] of [[first, one], [second, two]] as const) {
      expect(headers.get('Idempotency-Key')).toBeTruthy();
      expect(replay.request.headers.get('Idempotency-Key')).toBe(headers.get('Idempotency-Key'));
      expect(replay.request.headers.get('Authorization')).toBe('Bearer new');
      expect(replay.request.headers.get('Accept-Language')).toBe('uk');
    }
    one.flush({ ok: true });
    two.flush({ detail: 'Try again' }, unavailable);
    expect(next).toHaveBeenCalledWith({ ok: true });
    expect(isApiError(error.mock.calls[0][0])).toBe(true);
    expect(extractApiError(error.mock.calls[0][0], 'fallback')).toBe('Try again');
    expect(store.accessToken()).toBe('new');
    expect(clear).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    requests.verify();
  });

  it.each(['network', '503'])('retains the session after a transient refresh failure (%s)', kind => {
    const { send, requests, navigate, store, clear, error } = setup();
    send('/api/one');
    const refresh = requests.expectOne('/api/auth/refresh');
    if (kind === 'network') refresh.error(new ProgressEvent('error'));
    else refresh.flush({}, unavailable);
    expect(error).toHaveBeenCalledTimes(1);
    expect(store.accessToken()).toBe('expired');
    expect(clear).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    requests.verify();
  });

  it.each(['refresh', 'replay'])('ends the session once for concurrent 401s on %s', stage => {
    const { send, requests, navigate, store, clear, error } = setup();
    send('/api/one');
    send('/api/two');
    const refresh = requests.expectOne('/api/auth/refresh');
    if (stage === 'refresh') refresh.flush({}, unauthorized);
    else {
      refresh.flush({ user, accessToken: 'new' });
      requests.expectOne('/api/one').flush({}, unauthorized);
      requests.expectOne('/api/two').flush({}, unauthorized);
    }
    expect(error).toHaveBeenCalledTimes(2);
    expect(store.isAuthenticated()).toBe(false);
    expect(clear).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/auth/login'], {
      queryParams: { returnUrl: '/app/courses' },
    });
    requests.verify();
  });

  it('never applies a late refresh or replays an old operation under a different user', () => {
    const { send, requests, store, error, navigate } = setup();
    send('/api/one');
    store.setSession({ user: { ...user, id: 'other' }, accessToken: 'other', expiresAtUtc: '' });
    requests.expectOne('/api/auth/refresh').flush({ user, accessToken: 'new' });
    expect(store.accessToken()).toBe('other');
    expect(navigate).not.toHaveBeenCalled();
    expect(error).toHaveBeenCalledTimes(1);
    requests.verify();
  });
});
