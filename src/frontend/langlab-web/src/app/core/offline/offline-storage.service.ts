import { HttpClient } from '@angular/common/http';
import { inject, Service, signal } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';

export interface OfflineLessonPackageDto {
  readonly lessonId: string;
  readonly moduleId: string;
  readonly moduleTitle: string;
  readonly modulePosition: number;
  readonly lessonPosition: number;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly contentJson: string | null;
  readonly revisionNumber: number;
}

export interface OfflineCourseManifestDto {
  readonly courseId: string;
  readonly courseSlug: string;
  readonly courseTitle: string;
  readonly targetLanguage: string;
  readonly levelCode: string;
  readonly manifestVersion: number;
  readonly checksumSha256: string;
  readonly generatedAtUtc: string;
  readonly lessons: readonly OfflineLessonPackageDto[];
}

export interface StoredOfflinePackage {
  readonly storageKey: string; // `${userId}:${courseId}`
  readonly userId: string;
  readonly courseId: string;
  readonly downloadedAtUtc: string;
  readonly manifest: OfflineCourseManifestDto;
}

export interface OfflineQueuedAction {
  readonly clientEventId: string;
  readonly userId: string;
  readonly lessonId: string;
  readonly lessonTitle: string;
  readonly kind: 'lesson_progress' | 'exercise_attempt';
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly activeDurationSec: number;
  readonly expectedRevisionNumber: number;
  readonly occurredAtUtc: string;
}

export interface OfflineSyncItemResultDto {
  readonly clientEventId: string;
  readonly lessonId: string;
  readonly status: 'Applied' | 'Duplicate' | 'RevokedAccess' | 'StaleRevision' | 'Invalid';
  readonly reason: string | null;
}

export interface OfflineSyncBatchResponse {
  readonly appliedCount: number;
  readonly duplicateCount: number;
  readonly rejectedCount: number;
  readonly results: readonly OfflineSyncItemResultDto[];
}

const DB_NAME = 'langlab_offline_v1';
const DB_VERSION = 1;
const STORE_PACKAGES = 'packages';
const STORE_ACTIONS = 'pendingActions';

@Service()
export class OfflineStorageService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  readonly isOnline = signal<boolean>(typeof navigator !== 'undefined' ? navigator.onLine : true);

  constructor() {
    if (typeof window !== 'undefined') {
      window.addEventListener('online', () => this.isOnline.set(true));
      window.addEventListener('offline', () => this.isOnline.set(false));
    }
  }

  private openDb(): Promise<IDBDatabase | null> {
    if (typeof indexedDB === 'undefined') {
      return Promise.resolve(null);
    }

    return new Promise((resolve, reject) => {
      const req = indexedDB.open(DB_NAME, DB_VERSION);
      req.onupgradeneeded = () => {
        const db = req.result;
        if (!db.objectStoreNames.contains(STORE_PACKAGES)) {
          const pkgStore = db.createObjectStore(STORE_PACKAGES, { keyPath: 'storageKey' });
          pkgStore.createIndex('byUser', 'userId', { unique: false });
        }
        if (!db.objectStoreNames.contains(STORE_ACTIONS)) {
          const actStore = db.createObjectStore(STORE_ACTIONS, { keyPath: 'clientEventId' });
          actStore.createIndex('byUser', 'userId', { unique: false });
        }
      };
      req.onsuccess = () => resolve(req.result);
      req.onerror = () => reject(req.error);
    });
  }

  fetchCourseManifest(courseId: string): Observable<OfflineCourseManifestDto> {
    return this.http.get<OfflineCourseManifestDto>(
      buildApiUrl(this.apiBaseUrl, `/api/me/offline/courses/${courseId}/manifest`),
    );
  }

  postSyncBatch(actions: readonly OfflineQueuedAction[]): Observable<OfflineSyncBatchResponse> {
    return this.http.post<OfflineSyncBatchResponse>(buildApiUrl(this.apiBaseUrl, '/api/me/offline/sync'), {
      actions: actions.map((a) => ({
        clientEventId: a.clientEventId,
        lessonId: a.lessonId,
        kind: a.kind,
        progressPercent: a.progressPercent,
        isCompleted: a.isCompleted,
        activeDurationSec: a.activeDurationSec,
        expectedRevisionNumber: a.expectedRevisionNumber,
        occurredAtUtc: a.occurredAtUtc,
      })),
    });
  }

  async downloadAndStoreCourse(userId: string, courseId: string): Promise<StoredOfflinePackage> {
    const manifest = await firstValueFrom(this.fetchCourseManifest(courseId));
    const entry: StoredOfflinePackage = {
      storageKey: `${userId}:${courseId}`,
      userId,
      courseId,
      downloadedAtUtc: new Date().toISOString(),
      manifest,
    };

    const db = await this.openDb();
    if (db) {
      await new Promise<void>((resolve, reject) => {
        const tx = db.transaction(STORE_PACKAGES, 'readwrite');
        tx.objectStore(STORE_PACKAGES).put(entry);
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      });
      db.close();
    }

    return entry;
  }

  async listPackagesForUser(userId: string): Promise<readonly StoredOfflinePackage[]> {
    const db = await this.openDb();
    if (!db) return [];
    try {
      return await new Promise<readonly StoredOfflinePackage[]>((resolve, reject) => {
        const tx = db.transaction(STORE_PACKAGES, 'readonly');
        const index = tx.objectStore(STORE_PACKAGES).index('byUser');
        const req = index.getAll(userId);
        req.onsuccess = () => resolve((req.result as StoredOfflinePackage[]) ?? []);
        req.onerror = () => reject(req.error);
      });
    } finally {
      db.close();
    }
  }

  async deletePackage(userId: string, courseId: string): Promise<void> {
    const db = await this.openDb();
    if (!db) return;
    try {
      await new Promise<void>((resolve, reject) => {
        const tx = db.transaction(STORE_PACKAGES, 'readwrite');
        tx.objectStore(STORE_PACKAGES).delete(`${userId}:${courseId}`);
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      });
    } finally {
      db.close();
    }
  }

  async enqueueAction(action: OfflineQueuedAction): Promise<void> {
    const db = await this.openDb();
    if (!db) return;
    try {
      await new Promise<void>((resolve, reject) => {
        const tx = db.transaction(STORE_ACTIONS, 'readwrite');
        tx.objectStore(STORE_ACTIONS).put(action);
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      });
    } finally {
      db.close();
    }
  }

  async listPendingActions(userId: string): Promise<readonly OfflineQueuedAction[]> {
    const db = await this.openDb();
    if (!db) return [];
    try {
      return await new Promise<readonly OfflineQueuedAction[]>((resolve, reject) => {
        const tx = db.transaction(STORE_ACTIONS, 'readonly');
        const index = tx.objectStore(STORE_ACTIONS).index('byUser');
        const req = index.getAll(userId);
        req.onsuccess = () => resolve((req.result as OfflineQueuedAction[]) ?? []);
        req.onerror = () => reject(req.error);
      });
    } finally {
      db.close();
    }
  }

  async removePendingActions(eventIds: readonly string[]): Promise<void> {
    if (eventIds.length === 0) return;
    const db = await this.openDb();
    if (!db) return;
    try {
      await new Promise<void>((resolve, reject) => {
        const tx = db.transaction(STORE_ACTIONS, 'readwrite');
        const store = tx.objectStore(STORE_ACTIONS);
        for (const id of eventIds) {
          store.delete(id);
        }
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      });
    } finally {
      db.close();
    }
  }

  /**
   * Privacy requirement (#55 [X06]): logout MUST wipe private offline course packages and queued actions from IndexedDB.
   */
  async clearAllPrivateData(): Promise<void> {
    const db = await this.openDb();
    if (!db) return;
    try {
      await new Promise<void>((resolve, reject) => {
        const tx = db.transaction([STORE_PACKAGES, STORE_ACTIONS], 'readwrite');
        tx.objectStore(STORE_PACKAGES).clear();
        tx.objectStore(STORE_ACTIONS).clear();
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      });
    } catch {
      // ignore IndexedDB cleanup failure during logout
    } finally {
      db.close();
    }
  }
}
