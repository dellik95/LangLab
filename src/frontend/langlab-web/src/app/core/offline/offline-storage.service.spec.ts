import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';
import { of, Subject, throwError } from 'rxjs';
import { afterEach, beforeEach, vi } from 'vitest';
import { HttpErrorResponse } from '@angular/common/http';
import { SessionStore } from '../session/session.store';
import { OfflineCourseManifestDto, OfflineStorageService, StoredOfflinePackage } from './offline-storage.service';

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
      id, roles: ['Student'], activeTargetLanguage: 'es', uiLocale: 'uk', planCode: 'premium',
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
});
