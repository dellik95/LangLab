import { newActionId } from '../api/action-id';
import { SaveLessonProgressPayload } from '../progress/progress.models';
import { OfflineDatabase, STORE_ACTIONS, STORE_CABINET_CACHE } from './offline-database';
import {
  INITIAL_TRAINER_GENERATION, LocalOfflineLessonProgress, OfflineQueuedAction, OfflineSyncItemResultDto,
  StoredOfflinePackage,
} from './offline.models';

export type SyncIssue = Exclude<OfflineSyncItemResultDto['status'], 'Applied' | 'Duplicate'>;
type IssueCounts = Partial<Record<SyncIssue, number>>;

function issuesKey(userId: string): string {
  return `offline-sync-issues:${userId}`;
}

export class OfflineProgressQueue {
  constructor(private readonly db: OfflineDatabase) {}

  async list(userId: string): Promise<readonly OfflineQueuedAction[]> {
    const rows = await this.db.read<OfflineQueuedAction[]>(STORE_ACTIONS, store => store.index('byUser').getAll(userId));
    return (rows ?? []).sort((a, b) => a.occurredAtUtc.localeCompare(b.occurredAtUtc)
      || (a.sequence ?? 0) - (b.sequence ?? 0));
  }

  async issues(userId: string): Promise<IssueCounts> {
    const record = await this.db.read(STORE_CABINET_CACHE, store => store.get(issuesKey(userId)));
    return record?.value ?? {};
  }

  dismiss(userId: string, current: () => boolean) {
    return this.db.write(current, (_packages, _actions, cache) => cache.delete(issuesKey(userId)));
  }

  save(userId: string, lessonId: string, payload: SaveLessonProgressPayload,
       activeDurationSec: number, current: () => boolean) {
    const nowIso = payload.occurredAtUtc ?? new Date().toISOString();
    const eventId = payload.eventId ?? newActionId();
    return this.db.write<boolean>(current, (packages, actions, _cache, finish) => {
      const event = actions.get(eventId);
      const queued = actions.index('byUser').getAll(userId);
      const read = packages.index('byUser').getAll(userId);
      read.onsuccess = () => {
        if (event.result) {
          if (event.result.userId !== userId || event.result.lessonId !== lessonId) {
            actions.transaction.abort();
            return;
          }
          finish(true);
          return;
        }
        const stored: StoredOfflinePackage[] = read.result;
        const pkg = stored.find(p => p.manifest.lessons.some(l => l.lessonId === lessonId));
        const lesson = pkg?.manifest.lessons.find(l => l.lessonId === lessonId);
        const previous = pkg?.localProgress?.[lessonId];
        const expectedGeneration = payload.expectedGeneration ?? previous?.trainerGeneration
          ?? pkg?.manifest.trainerGenerations?.[lessonId] ?? INITIAL_TRAINER_GENERATION;
        if (pkg) {
          const isCompleted = payload.isCompleted || (!payload.resetTrainer && !!previous?.isCompleted);
          const progress: LocalOfflineLessonProgress = {
            trainerGeneration: payload.resetTrainer ? eventId : expectedGeneration,
            progressPercent: payload.progressPercent,
            isCompleted,
            stateJson: payload.stateJson,
            lastSectionId: payload.lastSectionId ?? previous?.lastSectionId ?? null,
            updatedAtUtc: nowIso,
            completedAtUtc: isCompleted ? previous?.completedAtUtc ?? nowIso : null,
          };
          packages.put({ ...pkg, localProgress: { ...pkg.localProgress, [lessonId]: progress } });
        }
        actions.put({
          clientEventId: eventId,
          sequence: (queued.result as OfflineQueuedAction[]).reduce((max, entry) => Math.max(max, entry.sequence ?? 0), 0) + 1,
          expectedGeneration,
          userId,
          lessonId,
          lessonTitle: lesson?.title ?? 'Lesson',
          kind: 'lesson_progress',
          progressPercent: payload.progressPercent,
          isCompleted: payload.isCompleted,
          resetTrainer: payload.resetTrainer,
          activeDurationSec: Math.max(0, Math.round(payload.activeDurationSec ?? activeDurationSec)),
          expectedRevisionNumber: lesson?.revisionNumber ?? 0,
          occurredAtUtc: nowIso,
          stateJson: payload.stateJson,
          lastSectionId: payload.lastSectionId ?? null,
        } satisfies OfflineQueuedAction);
        finish(true);
      };
    });
  }

  // Settle only this owner's submitted IDs. Keep rejection counts, never revoked lesson content.
  settle(userId: string, current: () => boolean, results: readonly OfflineSyncItemResultDto[], deniedCourse?: string) {
    return this.db.write<readonly string[]>(current, (packages, actions, cache, finish) => {
      const key = issuesKey(userId);
      const issues = cache.get(key);
      const stored = packages.index('byUser').getAll(userId);
      const pending = actions.index('byUser').getAll(userId);
      pending.onsuccess = () => {
        const counts: IssueCounts = issues.result?.value ?? {};
        const statuses = new Map(results.map(result => [result.clientEventId, result.status]));
        const revokedLessons = new Set(results.filter(r => r.status === 'RevokedAccess').map(r => r.lessonId));
        const removed: string[] = [];
        for (const pkg of stored.result as StoredOfflinePackage[]) {
          if (pkg.courseId !== deniedCourse && !pkg.manifest.lessons.some(l => revokedLessons.has(l.lessonId))) continue;
          for (const lesson of pkg.manifest.lessons) revokedLessons.add(lesson.lessonId);
          removed.push(pkg.courseId);
          packages.delete(pkg.storageKey);
        }
        for (const action of pending.result as OfflineQueuedAction[]) {
          const status = statuses.get(action.clientEventId) ??
            (revokedLessons.has(action.lessonId) ? 'RevokedAccess' : undefined);
          if (!status) continue;
          actions.delete(action.clientEventId);
          if (status !== 'Applied' && status !== 'Duplicate') {
            counts[status] = (counts[status] ?? 0) + 1;
          }
        }
        if (Object.keys(counts).length) cache.put({ key, value: counts, updatedAtUtc: new Date().toISOString() });
        finish(removed);
      };
    });
  }
}
