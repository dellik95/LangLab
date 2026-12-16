import { PublishedCoursesApiService } from '../../core/content/published-courses-api.service';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { convertToParamMap } from '@angular/router';
import { expect, it, vi } from 'vitest';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { decodeCatalogQuery, loadCatalog } from './catalog-query';

it('cancels the superseded HTTP query and never substitutes downloads for a denied request', async () => {
  const listPackagesForUser = vi.fn();
  TestBed.configureTestingModule({ providers: [
    provideHttpClient(), provideHttpClientTesting(),
    { provide: OfflineStorageService, useValue: { listPackagesForUser } },
  ] });
  const api = TestBed.inject(PublishedCoursesApiService);
  const offline = TestBed.inject(OfflineStorageService);
  const http = TestBed.inject(HttpTestingController);
  const filters = decodeCatalogQuery(convertToParamMap({ level: 'intro', program: 'Local' }), ['Intro']);
  const params = { filters, isOnline: true, offlineOwner: 'alice' };
  const controller = new AbortController();
  const first = loadCatalog(api, offline, params, controller.signal);
  const pending = http.expectOne('/api/courses');
  expect(pending.request.body.levelCode).toBe('Intro');
  controller.abort();
  expect(pending.cancelled).toBe(true);
  await expect(first).rejects.toMatchObject({ name: 'AbortError' });

  const second = loadCatalog(api, offline, { ...params, filters: { ...filters, q: 'hola' } }, new AbortController().signal);
  const latest = http.expectOne('/api/courses');
  expect(latest.request.body.search).toBe('hola');
  latest.flush({}, { status: 403, statusText: 'Forbidden' });
  await expect(second).rejects.toMatchObject({ status: 403 });
  expect(listPackagesForUser).not.toHaveBeenCalled();
  http.verify();
});
