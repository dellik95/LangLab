import { signal } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';
import { OfflineProgressQueue } from './offline-progress-queue';
import { OfflineQueuedAction, OfflineSyncBatchResponse } from './offline.models';

const MAX_BATCH_SIZE = 100;
const SYNC_STATUSES = new Set(['Applied', 'Duplicate', 'RevokedAccess', 'StaleRevision', 'Invalid', 'Conflict']);

export class OfflineSyncCoordinator {
  readonly syncing = signal(false);
  readonly lastSyncError = signal<string | null>(null);
  private active?: { userId: string; result: Promise<OfflineSyncBatchResponse | null> };

  constructor(private readonly queue: OfflineProgressQueue) {}

  reset(): void {
    this.active = undefined;
    this.syncing.set(false);
    this.lastSyncError.set(null);
  }

  sync(userId: string, current: () => boolean, post: (batch: readonly OfflineQueuedAction[]) => Observable<OfflineSyncBatchResponse>,
       refresh: () => Promise<void>): Promise<OfflineSyncBatchResponse | null> {
    if (!current()) return Promise.resolve(null);
    if (this.active?.userId === userId) return this.active.result;
    this.syncing.set(true);
    this.lastSyncError.set(null);
    const result = this.drain(userId, current, post)
      .catch(() => {
        if (current()) this.lastSyncError.set('offline.syncFailed');
        return null;
      })
      .finally(async () => {
        try {
          if (current()) await refresh();
        } finally {
          if (this.active?.result === result) {
            this.active = undefined;
            this.syncing.set(false);
          }
        }
      });
    this.active = { userId, result };
    return result;
  }

  private async drain(userId: string, current: () => boolean,
                      post: (batch: readonly OfflineQueuedAction[]) => Observable<OfflineSyncBatchResponse>) {
    const initial = await this.queue.list(userId);
    if (!initial.length || !current()) return null;
    const remaining = new Set(initial.map(action => action.clientEventId));
    const results: OfflineSyncBatchResponse['results'][number][] = [];
    let appliedCount = 0, duplicateCount = 0, rejectedCount = 0;
    let pending = initial;
    while (pending.length && current()) {
      const batch = pending.slice(0, MAX_BATCH_SIZE);
      const response = await firstValueFrom(post(batch));
      if (!current()) return null;
      const submitted = new Map(batch.map(action => [action.clientEventId, action.lessonId]));
      for (const item of response.results) {
        if (!SYNC_STATUSES.has(item.status) || submitted.get(item.clientEventId) !== item.lessonId ||
            !submitted.delete(item.clientEventId)) throw new Error('Invalid offline sync result');
      }
      if (submitted.size) throw new Error('Incomplete offline sync results');
      const committed = await this.queue.settle(userId, current, response.results);
      if (!current()) return null;
      if (!committed) throw new Error('Offline sync could not commit');
      results.push(...response.results);
      appliedCount += response.appliedCount;
      duplicateCount += response.duplicateCount;
      rejectedCount += response.rejectedCount;
      for (const item of response.results) remaining.delete(item.clientEventId);
      // A revoked course can remove actions that were originally in a later batch.
      pending = remaining.size
        ? (await this.queue.list(userId)).filter(action => remaining.has(action.clientEventId))
        : [];
    }
    return current() ? { appliedCount, duplicateCount, rejectedCount, results } : null;
  }
}
