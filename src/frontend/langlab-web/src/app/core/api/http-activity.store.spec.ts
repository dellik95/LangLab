import { HttpClient, HttpContext, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  HTTP_ACTIVITY_LABEL,
  SKIP_HTTP_ACTIVITY,
  httpActivityInterceptor,
} from './http-activity.interceptor';
import { HttpActivityStore } from './http-activity.store';

describe('HttpActivityStore & httpActivityInterceptor', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  let store: HttpActivityStore;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([httpActivityInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
    store = TestBed.inject(HttpActivityStore);
  });

  afterEach(() => {
    controller.verify();
    vi.useRealTimers();
  });

  it('shows top bar and contextual status pill immediately for API mutations and hides cleanly after completion', () => {
    http.post('/api/admin/ai/playground/run', {}).subscribe();

    expect(store.activeCount()).toBe(1);
    expect(store.mutationCount()).toBe(1);
    expect(store.showTopBar()).toBe(true);
    expect(store.showStatusPill()).toBe(true);
    expect(store.statusLabelKey()).toBe('activity.runningPlayground');

    controller.expectOne('/api/admin/ai/playground/run').flush({});
    expect(store.activeCount()).toBe(0);

    vi.advanceTimersByTime(300);
    expect(store.showTopBar()).toBe(false);
    expect(store.showStatusPill()).toBe(false);
  });

  it('debounces fast GET requests and reveals indicators for slower GETs', () => {
    http.get('/api/admin/ai/runtime').subscribe();

    expect(store.activeCount()).toBe(1);
    expect(store.showTopBar()).toBe(false);
    expect(store.showStatusPill()).toBe(false);

    vi.advanceTimersByTime(150);
    expect(store.showTopBar()).toBe(true);
    expect(store.showStatusPill()).toBe(false);

    vi.advanceTimersByTime(350);
    expect(store.showStatusPill()).toBe(true);
    expect(store.statusLabelKey()).toBe('activity.loadingData');

    controller.expectOne('/api/admin/ai/runtime').flush({});
    vi.advanceTimersByTime(300);
    expect(store.showTopBar()).toBe(false);
    expect(store.showStatusPill()).toBe(false);
  });

  it('honors custom HTTP_ACTIVITY_LABEL and SKIP_HTTP_ACTIVITY context tokens', () => {
    http
      .put('/api/me/profile', {}, { context: new HttpContext().set(HTTP_ACTIVITY_LABEL, 'activity.publishing') })
      .subscribe();
    expect(store.statusLabelKey()).toBe('activity.publishing');
    controller.expectOne('/api/me/profile').flush({});
    vi.advanceTimersByTime(300);

    http
      .get('/api/me/dashboard', { context: new HttpContext().set(SKIP_HTTP_ACTIVITY, true) })
      .subscribe();
    expect(store.activeCount()).toBe(0);
    controller.expectOne('/api/me/dashboard').flush({});
  });
});
