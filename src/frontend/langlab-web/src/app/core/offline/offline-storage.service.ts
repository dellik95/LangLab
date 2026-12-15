import { HttpClient } from '@angular/common/http';
import { newActionId } from '../api/action-id';
import { DestroyRef, inject, Service, signal } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { DashboardDto } from '../progress/progress.models';
import { AuthenticatedUserDto, ENTITLEMENT_KEYS, IDENTITY_ROLES, PLAN_CODES } from '../session/session.store';
import type {
  CourseProgressSummaryDto,
  LessonProgressDto,
  PublicCourseCardDto,
  PublicCourseDetailDto,
  PublicSyllabusModuleDto,
  PublishedLessonDto,
  SaveLessonProgressPayload,
} from '../../features/catalog/catalog-api.service';

export const INITIAL_TRAINER_GENERATION = '00000000-0000-0000-0000-000000000000';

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
  readonly trainerGenerations?: Readonly<Record<string, string>>;
  readonly courseId: string;
  readonly courseSlug: string;
  readonly courseTitle: string;
  readonly targetLanguage: string;
  readonly levelCode: string;
  readonly manifestVersion: number;
  readonly checksumSha256: string;
  readonly generatedAtUtc: string;
  readonly lessons: readonly OfflineLessonPackageDto[];
  readonly summary?: string;
  readonly coverUrl?: string | null;
  readonly instructionLocale?: string;
  readonly levelScale?: string;
  readonly program?: string | null;
}

export interface LocalOfflineLessonProgress {
  readonly trainerGeneration?: string;
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly stateJson: string;
  readonly lastSectionId: string | null;
  readonly updatedAtUtc: string;
  readonly completedAtUtc: string | null;
}

export interface StoredOfflinePackage {
  readonly storageKey: string; // `${userId}:${courseId}`
  readonly userId: string;
  readonly courseId: string;
  readonly downloadedAtUtc: string;
  readonly manifest: OfflineCourseManifestDto;
  readonly localProgress?: Readonly<Record<string, LocalOfflineLessonProgress>>;
}

export interface OfflineQueuedAction {
  readonly expectedGeneration?: string;
  readonly resetTrainer?: boolean;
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
  readonly stateJson?: string | null;
  readonly lastSectionId?: string | null;
}

export interface OfflineSyncItemResultDto {
  readonly clientEventId: string;
  readonly lessonId: string;
  readonly status: 'Applied' | 'Duplicate' | 'RevokedAccess' | 'StaleRevision' | 'Invalid' | 'Conflict';
  readonly reason: string | null;
}

export interface OfflineSyncBatchResponse {
  readonly appliedCount: number;
  readonly duplicateCount: number;
  readonly rejectedCount: number;
  readonly results: readonly OfflineSyncItemResultDto[];
}

export interface OfflineSessionSnapshot {
  readonly user: AuthenticatedUserDto;
  readonly cachedAtUtc: string;
  readonly expiresAtUtc: string;
}

interface CabinetCacheRecord<T = unknown> {
  readonly key: string;
  readonly value: T;
  readonly updatedAtUtc: string;
}

const DB_NAME = 'langlab_offline_v1';
const DB_VERSION = 2;
const STORE_PACKAGES = 'packages';
const STORE_ACTIONS = 'pendingActions';
const STORE_CABINET_CACHE = 'cabinetCache';
const SESSION_SNAPSHOT_KEY = 'offline-session';
const SESSION_TTL_MS = 14 * 24 * 60 * 60 * 1000;
const AUTO_REFRESH_TTL_MS = 15 * 60 * 1000;

function hasUserOfflineEntitlement(user: AuthenticatedUserDto): boolean {
  const isAdmin = user.roles.some(
    (r) => r.toLowerCase() === IDENTITY_ROLES.administrator.toLowerCase(),
  );
  if (isAdmin) return true;
  if (user.entitlements && Object.prototype.hasOwnProperty.call(user.entitlements, ENTITLEMENT_KEYS.mobileOffline)) {
    return Boolean(user.entitlements[ENTITLEMENT_KEYS.mobileOffline]);
  }
  const normalizedPlan = (user.planCode ?? PLAN_CODES.free).toLowerCase();
  return normalizedPlan === PLAN_CODES.premium || normalizedPlan === PLAN_CODES.team;
}

@Service()
export class OfflineStorageService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  readonly isOnline = signal<boolean>(typeof navigator !== 'undefined' ? navigator.onLine : true);
  readonly downloadedCourseIds = signal<ReadonlySet<string>>(new Set());
  readonly syncingCourseIds = signal<ReadonlySet<string>>(new Set());
  readonly pendingSyncCount = signal<number>(0);
  readonly syncing = signal<boolean>(false);
  readonly lastSyncError = signal<string | null>(null);

  private readonly destroyRef = inject(DestroyRef);
  private readonly inFlightDownloads = new Map<string, Promise<StoredOfflinePackage | null>>();

  constructor() {
    if (typeof window !== 'undefined') {
      const onOnline = () => this.isOnline.set(true);
      const onOffline = () => this.isOnline.set(false);
      window.addEventListener('online', onOnline);
      window.addEventListener('offline', onOffline);
      this.destroyRef.onDestroy(() => {
        window.removeEventListener('online', onOnline);
        window.removeEventListener('offline', onOffline);
      });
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
        if (!db.objectStoreNames.contains(STORE_CABINET_CACHE)) {
          db.createObjectStore(STORE_CABINET_CACHE, { keyPath: 'key' });
        }
      };
      req.onsuccess = () => resolve(req.result);
      req.onerror = () => reject(req.error);
    });
  }

  async hydrateIndex(userId: string): Promise<void> {
    try {
      const [pkgs, queue] = await Promise.all([
        this.listPackagesForUser(userId),
        this.listPendingActions(userId),
      ]);
      this.downloadedCourseIds.set(new Set(pkgs.map((p) => p.courseId)));
      this.pendingSyncCount.set(queue.length);
    } catch {
      // Keep graceful empty defaults when IndexedDB is unavailable (e.g., restricted private mode)
    }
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
        resetTrainer: a.resetTrainer,
        activeDurationSec: a.activeDurationSec,
        expectedRevisionNumber: a.expectedRevisionNumber,
        expectedGeneration: a.expectedGeneration,
        occurredAtUtc: a.occurredAtUtc,
        stateJson: a.stateJson ?? null,
        lastSectionId: a.lastSectionId ?? null,
      })),
    });
  }

  async downloadAndStoreCourse(
    userId: string,
    courseId: string,
    completedLessonIds?: readonly string[],
  ): Promise<StoredOfflinePackage> {
    const manifest = await firstValueFrom(this.fetchCourseManifest(courseId));
    const existing = await this.getPackageByCourseId(userId, courseId);

    const mergedProgress: Record<string, LocalOfflineLessonProgress> = {
      ...(existing?.localProgress ?? {}),
    };
    const queued = new Set((await this.listPendingActions(userId)).map(action => action.lessonId));
    for (const [id, progress] of Object.entries(mergedProgress)) {
      const current = manifest.trainerGenerations?.[id] ?? INITIAL_TRAINER_GENERATION;
      if (!queued.has(id) && (progress.trainerGeneration ?? INITIAL_TRAINER_GENERATION) !== current) {
        delete mergedProgress[id];
      }
    }
    const nowIso = new Date().toISOString();
    if (completedLessonIds) {
      for (const lessonId of completedLessonIds) {
        if (!mergedProgress[lessonId]) {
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

    const entry: StoredOfflinePackage = {
      storageKey: `${userId}:${courseId}`,
      userId,
      courseId,
      downloadedAtUtc: nowIso,
      manifest,
      localProgress: mergedProgress,
    };

    const db = await this.openDb();
    if (db) {
      try {
        await new Promise<void>((resolve, reject) => {
          const tx = db.transaction(STORE_PACKAGES, 'readwrite');
          tx.objectStore(STORE_PACKAGES).put(entry);
          tx.oncomplete = () => resolve();
          tx.onerror = () => reject(tx.error);
        });
      } finally {
        db.close();
      }
    }

    this.downloadedCourseIds.update((prev) => new Set([...prev, courseId]));
    return entry;
  }

  /**
   * Automatically caches or silently refreshes a single course for Pro+ subscribers.
   * Respects a freshness TTL and deduplicates concurrent requests so no manual download/update buttons are needed.
   */
  async ensureCourseAutoCached(
    userId: string,
    courseId: string,
    completedLessonIds?: readonly string[],
    forceRefresh = false,
  ): Promise<StoredOfflinePackage | null> {
    const existing = await this.getPackageByCourseId(userId, courseId);
    if (!this.isOnline()) {
      return existing;
    }

    const isFresh =
      existing !== null &&
      !forceRefresh &&
      Date.now() - Date.parse(existing.downloadedAtUtc) < AUTO_REFRESH_TTL_MS;

    if (isFresh && existing) {
      this.downloadedCourseIds.update((prev) =>
        prev.has(courseId) ? prev : new Set([...prev, courseId]),
      );
      return existing;
    }

    const key = `${userId}:${courseId}`;
    const inflight = this.inFlightDownloads.get(key);
    if (inflight) {
      return inflight;
    }

    const promise = (async (): Promise<StoredOfflinePackage | null> => {
      this.syncingCourseIds.update((prev) => new Set([...prev, courseId]));
      try {
        return await this.downloadAndStoreCourse(userId, courseId, completedLessonIds);
      } catch {
        // Silent background fallback: keep existing cached package if available
        return existing;
      } finally {
        this.inFlightDownloads.delete(key);
        this.syncingCourseIds.update((prev) => {
          const next = new Set(prev);
          next.delete(courseId);
          return next;
        });
      }
    })();

    this.inFlightDownloads.set(key, promise);
    return promise;
  }

  /**
   * Automatically synchronizes offline packages for Pro+ subscribers against the live catalog:
   * - Prunes cached courses that are no longer published/present in the catalog.
   * - Silently caches new courses and refreshes stale packages in the background.
   */
  async autoSyncCatalogCourses(
    userId: string,
    publishedCourses: readonly PublicCourseCardDto[],
  ): Promise<void> {
    if (!this.isOnline()) {
      return;
    }

    const validIds = new Set(publishedCourses.map((c) => c.id));
    try {
      const stored = await this.listPackagesForUser(userId);
      for (const pkg of stored) {
        if (!validIds.has(pkg.courseId)) {
          await this.deletePackage(userId, pkg.courseId);
        }
      }
    } catch {
      // Ignore pruning failures when IndexedDB is restricted
    }

    for (const course of publishedCourses) {
      if (!this.isOnline()) {
        break;
      }
      await this.ensureCourseAutoCached(userId, course.id);
    }
  }

  async getPackageByCourseId(userId: string, courseId: string): Promise<StoredOfflinePackage | null> {
    const db = await this.openDb();
    if (!db) return null;
    try {
      return await new Promise<StoredOfflinePackage | null>((resolve, reject) => {
        const tx = db.transaction(STORE_PACKAGES, 'readonly');
        const req = tx.objectStore(STORE_PACKAGES).get(`${userId}:${courseId}`);
        req.onsuccess = () => resolve((req.result as StoredOfflinePackage | undefined) ?? null);
        req.onerror = () => reject(req.error);
      });
    } finally {
      db.close();
    }
  }

  async getPackageBySlug(userId: string, slug: string): Promise<StoredOfflinePackage | null> {
    const packages = await this.listPackagesForUser(userId);
    const normalized = slug.trim().toLowerCase();
    return packages.find((p) => p.manifest.courseSlug.toLowerCase() === normalized) ?? null;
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
    if (db) {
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

    this.downloadedCourseIds.update((prev) => {
      const next = new Set(prev);
      next.delete(courseId);
      return next;
    });
  }

  buildCatalogCardsFromPackages(packages: readonly StoredOfflinePackage[]): readonly PublicCourseCardDto[] {
    return packages.map((pkg) => {
      const moduleIds = new Set(pkg.manifest.lessons.map((l) => l.moduleId));
      return {
        id: pkg.manifest.courseId,
        slug: pkg.manifest.courseSlug,
        targetLanguage: pkg.manifest.targetLanguage,
        instructionLocale: pkg.manifest.instructionLocale ?? 'uk',
        levelScale: pkg.manifest.levelScale ?? 'CEFR',
        levelCode: pkg.manifest.levelCode,
        program: pkg.manifest.program ?? null,
        title: pkg.manifest.courseTitle,
        summary: pkg.manifest.summary ?? '',
        coverUrl: pkg.manifest.coverUrl ?? null,
        moduleCount: moduleIds.size,
        lessonCount: pkg.manifest.lessons.length,
      };
    });
  }

  buildCourseDetailFromPackage(pkg: StoredOfflinePackage): PublicCourseDetailDto {
    const syllabus = this.buildSyllabusModules(pkg.manifest.lessons);
    return {
      id: pkg.manifest.courseId,
      slug: pkg.manifest.courseSlug,
      targetLanguage: pkg.manifest.targetLanguage,
      instructionLocale: pkg.manifest.instructionLocale ?? 'uk',
      levelScale: pkg.manifest.levelScale ?? 'CEFR',
      levelCode: pkg.manifest.levelCode,
      program: pkg.manifest.program ?? null,
      title: pkg.manifest.courseTitle,
      summary: pkg.manifest.summary ?? '',
      coverUrl: pkg.manifest.coverUrl ?? null,
      modules: syllabus,
    };
  }

  buildCourseProgressFromPackage(pkg: StoredOfflinePackage): CourseProgressSummaryDto {
    const localProgress = pkg.localProgress ?? {};
    const completedLessonIds = pkg.manifest.lessons
      .filter((l) => Boolean(localProgress[l.lessonId]?.isCompleted))
      .map((l) => l.lessonId);
    const totalLessons = pkg.manifest.lessons.length;
    const completedLessons = completedLessonIds.length;
    const progressPercent = totalLessons > 0 ? Math.round((completedLessons / totalLessons) * 100) : 0;

    return {
      courseId: pkg.manifest.courseId,
      courseSlug: pkg.manifest.courseSlug,
      totalLessons,
      completedLessons,
      progressPercent,
      completedLessonIds,
    };
  }

  async findLessonAsPublishedDto(userId: string, lessonId: string): Promise<PublishedLessonDto | null> {
    const packages = await this.listPackagesForUser(userId);
    for (const pkg of packages) {
      const idx = pkg.manifest.lessons.findIndex((l) => l.lessonId === lessonId);
      if (idx < 0) continue;

      const lesson = pkg.manifest.lessons[idx];
      const prevLesson = idx > 0 ? pkg.manifest.lessons[idx - 1] : null;
      const nextLesson = idx + 1 < pkg.manifest.lessons.length ? pkg.manifest.lessons[idx + 1] : null;
      const localMap = pkg.localProgress ?? {};
      const generation = pkg.manifest.trainerGenerations?.[lessonId];
      const local = localMap[lessonId] ?? (generation ? {
        trainerGeneration: generation, progressPercent: 0, isCompleted: false, stateJson: '{}',
        lastSectionId: null, updatedAtUtc: pkg.downloadedAtUtc, completedAtUtc: null,
      } : null);
      const progress: LessonProgressDto | null = local
        ? {
            lessonId,
            progressPercent: local.progressPercent,
            trainerGeneration: local.trainerGeneration ?? generation,
            isCompleted: local.isCompleted,
            stateJson: local.stateJson,
            updatedAtUtc: local.updatedAtUtc,
            completedAtUtc: local.completedAtUtc,
            lastSectionId: local.lastSectionId,
          }
        : null;

      const completedLessonIds = Object.entries(localMap)
        .filter(([, p]) => p.isCompleted)
        .map(([id]) => id);

      return {
        id: lesson.lessonId,
        courseId: pkg.manifest.courseId,
        courseSlug: pkg.manifest.courseSlug,
        courseTitle: pkg.manifest.courseTitle,
        targetLanguage: pkg.manifest.targetLanguage,
        moduleId: lesson.moduleId,
        moduleTitle: lesson.moduleTitle,
        slug: lesson.slug,
        title: lesson.title,
        summary: lesson.summary,
        theoryText: lesson.theoryText,
        examplesText: lesson.examplesText,
        contentJson: lesson.contentJson,
        previousLessonId: prevLesson?.lessonId ?? null,
        nextLessonId: nextLesson?.lessonId ?? null,
        syllabus: this.buildSyllabusModules(pkg.manifest.lessons),
        progress,
        completedLessonIds,
      };
    }

    return null;
  }

  async saveLocalLessonProgress(
    userId: string,
    lessonId: string,
    payload: SaveLessonProgressPayload,
    activeDurationSec = 0,
  ): Promise<void> {
    const nowIso = payload.occurredAtUtc ?? new Date().toISOString();
    const eventId = payload.eventId ?? newActionId();
    const packages = await this.listPackagesForUser(userId);
    let matchedLesson: OfflineLessonPackageDto | null = null;
    let updatedEntry: StoredOfflinePackage | undefined;
    let expectedGeneration = payload.expectedGeneration;

    for (const pkg of packages) {
      const found = pkg.manifest.lessons.find((l) => l.lessonId === lessonId);
      if (!found) continue;
      matchedLesson = found;

      const existingLocal = pkg.localProgress?.[lessonId];
      expectedGeneration ??= existingLocal?.trainerGeneration ?? pkg.manifest.trainerGenerations?.[lessonId] ?? INITIAL_TRAINER_GENERATION;
      const isCompleted = payload.isCompleted || (!payload.resetTrainer && !!existingLocal?.isCompleted);
      updatedEntry = {
        ...pkg,
        localProgress: {
          ...(pkg.localProgress ?? {}),
          [lessonId]: {
              trainerGeneration: payload.resetTrainer ? eventId : expectedGeneration,
            progressPercent: payload.progressPercent,
            isCompleted,
            stateJson: payload.stateJson,
            lastSectionId: payload.lastSectionId ?? existingLocal?.lastSectionId ?? null,
            updatedAtUtc: nowIso,
            completedAtUtc: isCompleted ? existingLocal?.completedAtUtc ?? nowIso : null,
          },
        },
      };

      break;
    }

    await this.enqueueAction({
      clientEventId: eventId,
      expectedGeneration: expectedGeneration ?? INITIAL_TRAINER_GENERATION,
      userId,
      lessonId,
      lessonTitle: matchedLesson?.title ?? 'Lesson',
      kind: 'lesson_progress',
      progressPercent: payload.progressPercent,
      isCompleted: payload.isCompleted,
      resetTrainer: payload.resetTrainer,
      activeDurationSec: Math.max(0, Math.round(payload.activeDurationSec ?? activeDurationSec)),
      expectedRevisionNumber: matchedLesson?.revisionNumber ?? 0,
      occurredAtUtc: nowIso,
      stateJson: payload.stateJson,
      lastSectionId: payload.lastSectionId ?? null,
    }, updatedEntry);
  }

  private async enqueueAction(action: OfflineQueuedAction, updatedEntry?: StoredOfflinePackage): Promise<void> {
    const db = await this.openDb();
    if (!db) return;
    try {
      await new Promise<void>((resolve, reject) => {
        const tx = db.transaction([STORE_ACTIONS, STORE_PACKAGES], 'readwrite');
        if (updatedEntry) tx.objectStore(STORE_PACKAGES).put(updatedEntry);
        tx.objectStore(STORE_ACTIONS).put(action);
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      });
    } finally {
      db.close();
    }

    const pending = await this.listPendingActions(action.userId);
    this.pendingSyncCount.set(pending.length);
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

  async syncPendingActions(userId: string): Promise<OfflineSyncBatchResponse | null> {
    if (!this.isOnline() || this.syncing()) {
      return null;
    }

    const actions = await this.listPendingActions(userId);
    if (actions.length === 0) {
      this.pendingSyncCount.set(0);
      return null;
    }

    this.syncing.set(true);
    this.lastSyncError.set(null);
    try {
      const ordered = [...actions].sort((a, b) => a.occurredAtUtc.localeCompare(b.occurredAtUtc));
      const results: OfflineSyncItemResultDto[] = [];
      let appliedCount = 0;
      let duplicateCount = 0;
      let rejectedCount = 0;
      const batchSize = 100;
      for (let start = 0; start < ordered.length; start += batchSize) {
        const batch = await firstValueFrom(this.postSyncBatch(ordered.slice(start, start + batchSize)));
        await this.removePendingActions(batch.results.map(result => result.clientEventId));
        results.push(...batch.results);
        appliedCount += batch.appliedCount;
        duplicateCount += batch.duplicateCount;
        rejectedCount += batch.rejectedCount;
      }
      const remaining = await this.listPendingActions(userId);
      this.pendingSyncCount.set(remaining.length);
      return { appliedCount, duplicateCount, rejectedCount, results };
    } catch (err: unknown) {
      const e = err as { detail?: string; message?: string };
      this.lastSyncError.set(e?.detail ?? e?.message ?? 'Offline sync failed');
      return null;
    } finally {
      this.syncing.set(false);
    }
  }

  async saveOfflineSessionSnapshot(user: AuthenticatedUserDto): Promise<void> {
    if (!hasUserOfflineEntitlement(user)) {
      await this.clearAllPrivateData();
      return;
    }

    const now = Date.now();
    const snapshot: OfflineSessionSnapshot = {
      user,
      cachedAtUtc: new Date(now).toISOString(),
      expiresAtUtc: new Date(now + SESSION_TTL_MS).toISOString(),
    };
    await this.putCacheRecord(SESSION_SNAPSHOT_KEY, snapshot);
  }

  async readOfflineSessionSnapshot(): Promise<OfflineSessionSnapshot | null> {
    const snapshot = await this.getCacheRecord<OfflineSessionSnapshot>(SESSION_SNAPSHOT_KEY);
    if (!snapshot) return null;

    if (Date.now() > Date.parse(snapshot.expiresAtUtc) || !hasUserOfflineEntitlement(snapshot.user)) {
      await this.clearAllPrivateData();
      return null;
    }

    return snapshot;
  }

  async saveDashboardSnapshot(userId: string, dashboard: DashboardDto): Promise<void> {
    await this.putCacheRecord(`dashboard:${userId}`, dashboard);
  }

  async readDashboardSnapshot(userId: string): Promise<DashboardDto | null> {
    return this.getCacheRecord<DashboardDto>(`dashboard:${userId}`);
  }

  /**
   * Privacy requirement (#55 [X06]): logout or subscription downgrade MUST wipe all private offline packages,
   * queued actions, and cached cabinet/session snapshots from IndexedDB.
   */
  async clearAllPrivateData(): Promise<void> {
    this.downloadedCourseIds.set(new Set());
    this.pendingSyncCount.set(0);
    this.lastSyncError.set(null);

    const db = await this.openDb();
    if (!db) return;
    try {
      await new Promise<void>((resolve, reject) => {
        const stores = [STORE_PACKAGES, STORE_ACTIONS, STORE_CABINET_CACHE].filter((s) =>
          db.objectStoreNames.contains(s),
        );
        const tx = db.transaction(stores, 'readwrite');
        for (const s of stores) {
          tx.objectStore(s).clear();
        }
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      });
    } catch {
      // ignore IndexedDB cleanup failure during logout
    } finally {
      db.close();
    }
  }

  private async putCacheRecord<T>(key: string, value: T): Promise<void> {
    const db = await this.openDb();
    if (!db) return;
    try {
      const record: CabinetCacheRecord<T> = {
        key,
        value,
        updatedAtUtc: new Date().toISOString(),
      };
      await new Promise<void>((resolve, reject) => {
        const tx = db.transaction(STORE_CABINET_CACHE, 'readwrite');
        tx.objectStore(STORE_CABINET_CACHE).put(record);
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      });
    } catch {
      // ignore storage quota errors
    } finally {
      db.close();
    }
  }

  private async getCacheRecord<T>(key: string): Promise<T | null> {
    const db = await this.openDb();
    if (!db) return null;
    try {
      const record = await new Promise<CabinetCacheRecord<T> | undefined>((resolve, reject) => {
        const tx = db.transaction(STORE_CABINET_CACHE, 'readonly');
        const req = tx.objectStore(STORE_CABINET_CACHE).get(key);
        req.onsuccess = () => resolve(req.result as CabinetCacheRecord<T> | undefined);
        req.onerror = () => reject(req.error);
      });
      return record?.value ?? null;
    } catch {
      return null;
    } finally {
      db.close();
    }
  }

  private buildSyllabusModules(lessons: readonly OfflineLessonPackageDto[]): readonly PublicSyllabusModuleDto[] {
    const map = new Map<
      string,
      {
        id: string;
        title: string;
        summary: string;
        position: number;
        lessons: { id: string; slug: string; title: string; summary: string; position: number }[];
      }
    >();

    for (const l of lessons) {
      let mod = map.get(l.moduleId);
      if (!mod) {
        mod = {
          id: l.moduleId,
          title: l.moduleTitle,
          summary: '',
          position: l.modulePosition,
          lessons: [],
        };
        map.set(l.moduleId, mod);
      }
      mod.lessons.push({
        id: l.lessonId,
        slug: l.slug,
        title: l.title,
        summary: l.summary,
        position: l.lessonPosition,
      });
    }

    return Array.from(map.values())
      .sort((a, b) => a.position - b.position)
      .map((m) => ({
        ...m,
        lessons: m.lessons.sort((a, b) => a.position - b.position),
      }));
  }
}
