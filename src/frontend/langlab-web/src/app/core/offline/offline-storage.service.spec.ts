import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { IDBFactory, IDBObjectStore } from 'fake-indexeddb';
import { of, Subject, throwError } from 'rxjs';
import { afterEach, beforeEach, vi } from 'vitest';
import { HttpErrorResponse } from '@angular/common/http';
import { SessionStore } from '../session/session.store';
import { OfflineCourseManifestDto, OfflineStorageService, OfflineSyncBatchResponse, StoredOfflinePackage } from './offline-storage.service';

describe('offline trainer attempts', () => {
  it('uses the owner’s generation without local progress and preserves it when posting a reset', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const service = TestBed.inject(OfflineStorageService);
    const http = TestBed.inject(HttpTestingController);
    const generation = crypto.randomUUID();
    const lessonId = crypto.randomUUID();
    const eventId = crypto.randomUUID();
    const occurredAtUtc = new Date().toISOString();
    const pkg: StoredOfflinePackage = {
      userId: 'owner', courseId: 'course', storageKey: 'owner:course', downloadedAtUtc: occurredAtUtc,
      manifest: {
        courseId: 'course', courseSlug: 'demo', courseTitle: 'Demo', targetLanguage: 'es', levelCode: 'A1',
        manifestVersion: 1, checksumSha256: 'digest', generatedAtUtc: occurredAtUtc,
        trainerGenerations: { [lessonId]: generation },
        lessons: [{
          lessonId, moduleId: 'module', moduleTitle: 'Start', modulePosition: 1, lessonPosition: 1,
          slug: 'first', title: 'First', summary: '', theoryText: '', examplesText: '', contentJson: null, revisionNumber: 3,
        }],
      },
    };
    vi.spyOn(service, 'listPackagesForUser').mockResolvedValue([pkg]);
    const lesson = await service.findLessonAsPublishedDto('owner', lessonId);
    expect(lesson?.progress?.trainerGeneration).toBe(generation);
    service.postSyncBatch([{
      userId: 'owner', clientEventId: eventId, lessonId, lessonTitle: 'First', kind: 'lesson_progress',
      progressPercent: 0, isCompleted: false, activeDurationSec: 0, expectedRevisionNumber: 3,
      resetTrainer: true, expectedGeneration: generation, occurredAtUtc,
    }]).subscribe();
    const request = http.expectOne('/api/me/offline/sync');
    expect(request.request.body.actions[0]).toMatchObject({
      clientEventId: eventId, expectedGeneration: generation, resetTrainer: true, expectedRevisionNumber: 3,
    });
    request.flush({ appliedCount: 1, duplicateCount: 0, rejectedCount: 0, results: [] });
    http.verify();
  });
});

describe('offline package refresh', () => {
  let service: OfflineStorageService;
  let session: InstanceType<typeof SessionStore>;
  const manifest: OfflineCourseManifestDto = {
    courseId: 'c1', courseSlug: 'one', courseTitle: 'One', levelCode: 'A1', targetLanguage: 'es',
    manifestVersion: 1, checksumSha256: 'digest', generatedAtUtc: new Date().toISOString(),
    lessons: ['a', 'b'].map((lessonId, position) => ({
      lessonId, moduleId: 'm', moduleTitle: 'Start', modulePosition: 1, lessonPosition: position + 1,
      slug: lessonId, title: lessonId, summary: '', theoryText: '', examplesText: '', contentJson: null, revisionNumber: 1,
    })),
  };

  function signIn(id: string) {
    session.setSession({ accessToken: 'test', expiresAtUtc: '', user: {
      id, roles: ['Student'], activeTargetLanguage: 'es', uiLocale: 'uk', planCode: 'pro', entitlements: { 'mobile.offline': true },
      displayName: 'Student', email: 'test@example.com', onboardingCompleted: true,
    } });
  }

  beforeEach(() => {
    vi.stubGlobal('indexedDB', new IDBFactory());
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(OfflineStorageService);
    session = TestBed.inject(SessionStore);
    signIn('alice');
    vi.spyOn(service, 'fetchCourseManifest').mockReturnValue(of(manifest));
  });

  afterEach(() => vi.unstubAllGlobals());

  it('keeps concurrent progress, trainer resets and the pending queue during a refresh', async () => {
    await service.downloadAndStoreCourse('alice', 'c1');
    const eventId = crypto.randomUUID();
    await Promise.all([
      service.saveLocalLessonProgress('alice', 'a', { eventId, resetTrainer: true, isCompleted: false, stateJson: '{}', progressPercent: 0 }),
      service.downloadAndStoreCourse('alice', 'c1', ['a']),
      service.saveLocalLessonProgress('alice', 'b', { isCompleted: false, stateJson: '{"step":2}', progressPercent: 40 }),
    ]);
    const result = await service.getPackageByCourseId('alice', 'c1');
    expect(result?.localProgress?.['a']).toMatchObject({ isCompleted: false, trainerGeneration: eventId });
    expect(result?.localProgress?.['b']?.progressPercent).toBe(40);
    expect(await service.listPendingActions('alice')).toHaveLength(2);
  });

  it('keeps transient failures and removes only the explicitly revoked owner and course', async () => {
    await service.downloadAndStoreCourse('alice', 'c1');
    signIn('bob');
    await service.downloadAndStoreCourse('bob', 'c1');
    const failure = (status: number, code: string) => throwError(() => new HttpErrorResponse({ status, error: { code } }));
    const provider = vi.mocked(service.fetchCourseManifest);
    provider.mockReturnValueOnce(failure(503, 'unavailable')).mockReturnValueOnce(failure(403, 'OFFLINE_ACCESS_DENIED'));
    expect(await service.ensureCourseAutoCached('bob', 'c1', [], true)).toBeTruthy();
    expect(await service.ensureCourseAutoCached('bob', 'c1', [], true)).toBeNull();
    expect(await service.getPackageByCourseId('bob', 'c1')).toBeNull();
    expect(await service.getPackageByCourseId('alice', 'c1')).toBeTruthy();
  });

  it('does not re-create private packages when a late manifest arrives after logout or downgrade', async () => {
    await service.downloadAndStoreCourse('alice', 'c1');
    const response = new Subject<OfflineCourseManifestDto>();
    vi.mocked(service.fetchCourseManifest).mockReturnValue(response);
    const refresh = service.downloadAndStoreCourse('alice', 'c1');
    await service.clearAllPrivateData();
    response.next(manifest);
    expect(await refresh).toBeNull();
    expect(await service.listPackagesForUser('alice')).toEqual([]);
    expect(service.downloadedCourseIds().size).toBe(0);
  });

  const progress = { progressPercent: 40, isCompleted: false, stateJson: '{}' };

  it('coalesces concurrent sync and retries only the unfinished batch after a restart', async () => {
    await service.downloadAndStoreCourse('alice', 'c1');
    const occurredAtUtc = new Date().toISOString();
    const ids = Array.from({ length: 101 }, () => crypto.randomUUID());
    await Promise.all(ids.map(eventId => service.saveLocalLessonProgress('alice', 'a', { ...progress, eventId, occurredAtUtc })));
    const post = vi.spyOn(service, 'postSyncBatch').mockImplementationOnce(batch => of({
      results: batch.map(({ clientEventId, lessonId }) => ({ clientEventId, lessonId, status: 'Applied' as const, reason: null })),
      appliedCount: batch.length, duplicateCount: 0, rejectedCount: 0,
    })).mockReturnValueOnce(throwError(() => new Error('network')));
    const first = service.syncPendingActions('alice');
    expect(service.syncPendingActions('alice')).toBe(first);
    await first;
    expect(post).toHaveBeenCalledTimes(2);
    expect(post.mock.calls[0][0].map(a => a.clientEventId)).toEqual(ids.slice(0, 100));
    expect(service.pendingSyncCount()).toBe(1);
    expect(service.lastSyncError()).toBeTruthy();

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    session = TestBed.inject(SessionStore);
    service = TestBed.inject(OfflineStorageService);
    signIn('alice');
    const retry = vi.spyOn(service, 'postSyncBatch').mockReturnValue(of({
      results: [{ clientEventId: ids[100], lessonId: 'a', status: 'Duplicate', reason: null }],
      appliedCount: 0, duplicateCount: 1, rejectedCount: 0,
    }));
    expect((await service.syncPendingActions('alice'))?.duplicateCount).toBe(1);
    expect(retry.mock.calls[0][0].map(a => a.clientEventId)).toEqual([ids[100]]);
    expect(service.pendingSyncCount()).toBe(0);
  });

  it('drops progress from an older lesson but keeps its queued event bound to that version', async () => {
    const version = (lessonVersion: number) => of({
      ...manifest, lessons: manifest.lessons.map(lesson => ({ ...lesson, lessonVersion })),
    });
    vi.mocked(service.fetchCourseManifest).mockReturnValueOnce(version(1)).mockReturnValueOnce(version(2));
    await service.downloadAndStoreCourse('alice', 'c1');
    const eventId = crypto.randomUUID();
    await service.saveLocalLessonProgress('alice', 'a', { ...progress, eventId });
    await expect(service.saveLocalLessonProgress('alice', 'a', { ...progress, eventId, progressPercent: 70 })).rejects.toThrow();
    await service.downloadAndStoreCourse('alice', 'c1');
    expect((await service.getPackageByCourseId('alice', 'c1'))?.localProgress?.['a']).toBeUndefined();
    expect(await service.listPendingActions('alice')).toMatchObject([
      { clientEventId: eventId, expectedLessonVersion: 1, progressPercent: 40 },
    ]);
  });

  it('removes unpublished material while preserving events for server reconciliation', async () => {
    await service.downloadAndStoreCourse('alice', 'c1');
    await service.saveLocalLessonProgress('alice', 'a', progress);
    vi.mocked(service.fetchCourseManifest).mockReturnValueOnce(throwError(() =>
      new HttpErrorResponse({ status: 404, error: { code: 'content.course.not_found' } })));
    expect(await service.ensureCourseAutoCached('alice', 'c1', [], true)).toBeNull();
    expect(await service.listPackagesForUser('alice')).toEqual([]);
    expect(await service.listPendingActions('alice')).toHaveLength(1);
  });

  it('clears only a rejected completion and requests a fresh manifest', async () => {
    await service.downloadAndStoreCourse('alice', 'c1');
    await service.saveLocalLessonProgress('alice', 'a', { ...progress, isCompleted: true, progressPercent: 100 });
    await service.saveLocalLessonProgress('alice', 'b', progress);
    vi.spyOn(service, 'postSyncBatch').mockImplementation(batch => of({
      results: batch.map(({ clientEventId, lessonId }) => ({
        clientEventId, lessonId, status: lessonId === 'a' ? 'StaleRevision' as const : 'Applied' as const, reason: null,
      })),
      appliedCount: 1, duplicateCount: 0, rejectedCount: 1,
    }));
    await service.syncPendingActions('alice');
    const stored = await service.getPackageByCourseId('alice', 'c1');
    expect(stored?.localProgress?.['a']).toBeUndefined();
    expect(stored?.localProgress?.['b']).toMatchObject(progress);
    expect(stored?.needsRefresh).toBe(true);
    await service.ensureCourseAutoCached('alice', 'c1');
    expect(service.fetchCourseManifest).toHaveBeenCalledTimes(2);
  });

  it('persists terminal outcomes separately and purges the revoked package without a retry loop', async () => {
    await service.downloadAndStoreCourse('alice', 'c1');
    const statuses = ['StaleRevision', 'Invalid', 'Conflict', 'RevokedAccess'] as const;
    for (const _ of statuses) await service.saveLocalLessonProgress('alice', 'a', progress);
    const post = vi.spyOn(service, 'postSyncBatch').mockImplementation(batch => of({
      results: batch.map(({ clientEventId, lessonId }, i) => ({ clientEventId, lessonId, status: statuses[i], reason: null })),
      appliedCount: 0, duplicateCount: 0, rejectedCount: statuses.length,
    }));
    await service.syncPendingActions('alice');
    await service.syncPendingActions('alice');
    expect(post).toHaveBeenCalledOnce();
    expect(new Set(service.issues().map(i => i.status))).toEqual(new Set(statuses));
    expect(await service.listPackagesForUser('alice')).toEqual([]);
    await service.dismissIssues();
    expect(service.issues()).toEqual([]);
  });

  it('ignores a batch response after logout and never sends it as the next user', async () => {
    await service.saveLocalLessonProgress('alice', 'a', progress);
    const delayed = new Subject<OfflineSyncBatchResponse>();
    const post = vi.spyOn(service, 'postSyncBatch').mockReturnValue(delayed);
    const work = service.syncPendingActions('alice');
    await vi.waitFor(() => expect(post).toHaveBeenCalledOnce());
    session.clearSession();
    await service.clearAllPrivateData();
    signIn('bob');
    delayed.next({ results: [], appliedCount: 0, duplicateCount: 0, rejectedCount: 0 });
    expect(await work).toBeNull();
    expect(await service.syncPendingActions('alice')).toBeNull();
    expect(service.issues()).toEqual([]);
    expect(service.lastSyncError()).toBeNull();
    expect(service.syncing()).toBe(false);
  });

  it('reports absent and forbidden storage without claiming to have saved', async () => {
    for (const db of [undefined, { open() { throw new DOMException('denied', 'SecurityError'); } }]) {
      vi.stubGlobal('indexedDB', db);
      await expect(service.saveLocalLessonProgress('alice', 'a', progress)).rejects.toThrow();
      expect(service.storageFailed()).toBe(true);
      expect(service.pendingSyncCount()).toBe(0);
    }
  });

  it('keeps the original event when an action is retried or its identifier collides', async () => {
    const action = { ...progress, eventId: 'original' };
    await service.saveLocalLessonProgress('alice', 'a', action);
    await service.saveLocalLessonProgress('alice', 'a', action);
    await expect(service.saveLocalLessonProgress('alice', 'b', action)).rejects.toThrow();
    expect(await service.listPendingActions('alice')).toMatchObject([{ clientEventId: 'original', lessonId: 'a' }]);
  });

  it('rolls back both progress and action when storage quota aborts a write', async () => {
    await service.downloadAndStoreCourse('alice', 'c1');
    const put = IDBObjectStore.prototype.put;
    const spy = vi.spyOn(IDBObjectStore.prototype, 'put').mockImplementation(function (this: IDBObjectStore, value: unknown) {
      const result = put.call(this, value);
      if (this.name === 'pendingActions') this.transaction.abort();
      return result;
    });
    try {
      await expect(service.saveLocalLessonProgress('alice', 'a', progress)).rejects.toThrow();
      expect(await service.listPendingActions('alice')).toEqual([]);
      expect((await service.getPackageByCourseId('alice', 'c1'))?.localProgress).toEqual({});
    } finally { spy.mockRestore(); }
  });
});
