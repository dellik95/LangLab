import { OfflineDatabase, STORE_PACKAGES } from './offline-database';
import { INITIAL_TRAINER_GENERATION, LocalOfflineLessonProgress, OfflineCourseManifestDto, OfflineQueuedAction, StoredOfflinePackage } from './offline.models';

export class OfflinePackages {
  constructor(private readonly db: OfflineDatabase) {}

  async get(userId: string, courseId: string): Promise<StoredOfflinePackage | null> {
    return await this.db.read(STORE_PACKAGES, store => store.get(`${userId}:${courseId}`)) ?? null;
  }

  async list(userId: string): Promise<readonly StoredOfflinePackage[]> {
    return await this.db.read(STORE_PACKAGES, store => store.index('byUser').getAll(userId)) ?? [];
  }

  remove(userId: string, courseId: string, currentOwner: () => boolean) {
    return this.db.write(currentOwner, packages => packages.delete(`${userId}:${courseId}`));
  }

  save(userId: string, manifest: OfflineCourseManifestDto, currentOwner: () => boolean, completedLessonIds?: readonly string[]) {
    const courseId = manifest.courseId;
    return this.db.write<StoredOfflinePackage>(currentOwner, (packages, actions, _cache, finish) => {
      const current = packages.get(`${userId}:${courseId}`);
      const pending = actions.index('byUser').getAll(userId);
      pending.onsuccess = () => {
        const merged = this.mergeManifest(userId, manifest, current.result, pending.result, completedLessonIds);
        packages.put(merged);
        finish(merged);
      };
    });
  }

  private mergeManifest(
    userId: string,
    manifest: OfflineCourseManifestDto,
    existing: StoredOfflinePackage | undefined,
    pending: readonly OfflineQueuedAction[],
    completedLessonIds?: readonly string[],
  ): StoredOfflinePackage {
    const courseId = manifest.courseId;
    const mergedProgress: Record<string, LocalOfflineLessonProgress> = {
      ...(existing?.localProgress ?? {}),
    };
    const lessons = new Map(manifest.lessons.map(lesson => [lesson.lessonId, lesson]));
    const previous = new Map(existing?.manifest.lessons.map(lesson => [lesson.lessonId, lesson]));
    const queued = new Set(pending.map(action => action.lessonId));
    for (const [id, progress] of Object.entries(mergedProgress)) {
      const current = manifest.trainerGenerations?.[id] ?? INITIAL_TRAINER_GENERATION;
      const before = previous.get(id);
      const after = lessons.get(id);
      if (!before || !after || before.revisionNumber !== after.revisionNumber || before.lessonVersion !== after.lessonVersion ||
          (!queued.has(id) && (progress.trainerGeneration ?? INITIAL_TRAINER_GENERATION) !== current)) {
        delete mergedProgress[id];
      }
    }
    const nowIso = new Date().toISOString();
    if (completedLessonIds) {
      for (const lessonId of completedLessonIds) {
        if (lessons.has(lessonId) && !mergedProgress[lessonId] && !queued.has(lessonId)) {
          mergedProgress[lessonId] = {
            trainerGeneration: manifest.trainerGenerations?.[lessonId],
            progressPercent: 100,
            isCompleted: true,
            stateJson: '{}',
            lastSectionId: null,
            updatedAtUtc: nowIso,
            completedAtUtc: nowIso,
          };
        }
      }
    }

    return {
      storageKey: `${userId}:${courseId}`,
      userId,
      courseId,
      downloadedAtUtc: nowIso,
      manifest,
      localProgress: mergedProgress,
    };
  }
}
