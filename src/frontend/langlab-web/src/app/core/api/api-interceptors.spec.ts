import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { SessionCoordinator } from '../session/session-coordinator.service';
import { SessionStore } from '../session/session.store';
import { extractApiError, isApiError } from './api-error.model';
import {
  localeAndAuthInterceptor,
  problemDetailsErrorInterceptor,
  refreshTokenInterceptor,
} from './api-interceptors';

describe('HTTP Interceptors & ApiError extraction', () => {
  it('retries a 401 response after silent refresh when problemDetailsErrorInterceptor wraps refreshTokenInterceptor', () => {
    const refreshSingleFlight = vi.fn().mockReturnValue(of({ accessToken: 'new-jwt-token' }));

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(
          withInterceptors([
            problemDetailsErrorInterceptor,
            localeAndAuthInterceptor,
            refreshTokenInterceptor,
          ]),
        ),
        provideHttpClientTesting(),
        { provide: SessionCoordinator, useValue: { refreshSingleFlight } },
        { provide: SessionStore, useValue: { accessToken: () => 'expired-jwt' } },
      ],
    });

    const http = TestBed.inject(HttpClient);
    const httpTesting = TestBed.inject(HttpTestingController);

    let responseData: { ok: boolean } | null = null;
    http.get<{ ok: boolean }>('/api/courses').subscribe((res) => {
      responseData = res;
    });

    const firstReq = httpTesting.expectOne('/api/courses');
    expect(firstReq.request.headers.get('Authorization')).toBe('Bearer expired-jwt');
    firstReq.flush({ detail: 'Token expired' }, { status: 401, statusText: 'Unauthorized' });

    expect(refreshSingleFlight).toHaveBeenCalledTimes(1);

    const retryReq = httpTesting.expectOne('/api/courses');
    expect(retryReq.request.headers.get('Authorization')).toBe('Bearer new-jwt-token');
    retryReq.flush({ ok: true });

    expect(responseData).toEqual({ ok: true });
    httpTesting.verify();
  });

  it('normalizes final error to ApiError and redirects to login when refresh fails', () => {
    const refreshSingleFlight = vi.fn().mockReturnValue(throwError(() => new Error('Refresh expired')));

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(
          withInterceptors([
            problemDetailsErrorInterceptor,
            localeAndAuthInterceptor,
            refreshTokenInterceptor,
          ]),
        ),
        provideHttpClientTesting(),
        { provide: SessionCoordinator, useValue: { refreshSingleFlight } },
        { provide: SessionStore, useValue: { accessToken: () => 'expired-jwt' } },
      ],
    });

    const http = TestBed.inject(HttpClient);
    const httpTesting = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    const navSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    let caughtError: unknown = null;
    http.get('/api/courses').subscribe({
      error: (err) => {
        caughtError = err;
      },
    });

    const firstReq = httpTesting.expectOne('/api/courses');
    firstReq.flush({ detail: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' });

    expect(navSpy).toHaveBeenCalledWith(['/auth/login'], expect.any(Object));
    expect(isApiError(caughtError)).toBe(true);
    expect(extractApiError(caughtError, 'fallback')).toBe('Refresh expired');
    httpTesting.verify();
  });
});
