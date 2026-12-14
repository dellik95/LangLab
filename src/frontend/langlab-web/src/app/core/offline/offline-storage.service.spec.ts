import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { OfflineStorageService, StoredOfflinePackage } from './offline-storage.service';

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
