import { HttpClient } from '@angular/common/http';
import { OfflineDatabase, STORE_CABINET_CACHE } from './offline-database';
import { OfflinePackages } from './offline-packages';
import { OfflineProgressQueue, SyncIssue } from './offline-progress-queue';
import { OfflineSyncCoordinator } from './offline-sync-coordinator';
import {
  INITIAL_TRAINER_GENERATION, OfflineCourseManifestDto, OfflineLessonPackageDto, OfflineQueuedAction,
  OfflineSessionSnapshot, OfflineSyncBatchResponse, StoredOfflinePackage,
} from './offline.models';
export * from './offline.models';
import { DestroyRef, inject, Service, signal } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';
import { normalizeHttpError } from '../api/api-error.model';
import { HttpStatus } from '../constants/app.constants';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { DashboardDto } from '../progress/progress.models';
import { AuthenticatedUserDto, ENTITLEMENT_KEYS, IDENTITY_ROLES, PLAN_CODES, SessionStore } from '../session/session.store';
import type {
  CourseProgressSummaryDto,
  LessonProgressDto,
  PublicCourseCardDto,
  PublicCourseDetailDto,
  PublicSyllabusModuleDto,
  PublishedLessonDto,
  SaveLessonProgressPayload,
} from '../../features/catalog/catalog-api.service';

const COURSE_ACCESS_DENIED = 'OFFLINE_ACCESS_DENIED';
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
  private readonly session = inject(SessionStore);
  private storageVersion = 0;
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  readonly isOnline = signal<boolean>(typeof navigator !== 'undefined' ? navigator.onLine : true);
  readonly downloadedCourseIds = signal<ReadonlySet<string>>(new Set());
  readonly syncingCourseIds = signal<ReadonlySet<string>>(new Set());
  readonly pendingSyncCount = signal<number>(0);
  private readonly db = new OfflineDatabase();
  private readonly packages = new OfflinePackages(this.db);
  private readonly queue = new OfflineProgressQueue(this.db);
  private readonly sync = new OfflineSyncCoordinator(this.queue);
  readonly syncing = this.sync.syncing;
  readonly storageFailed = signal(false);
  readonly lastSyncError = this.sync.lastSyncError;
  readonly issues = signal<readonly { status: SyncIssue; count: number }[]>([]);
  private hydration = 0;

  private readonly destroyRef = inject(DestroyRef);
  private readonly inFlightDownloads = new Map<string, Promise<StoredOfflinePackage | null>>();

  constructor() {
    if (typeof window !== 'undefined') {
      const onOnline = () => { this.lastSyncError.set(null); this.isOnline.set(true); };
      const onOffline = () => this.isOnline.set(false);
      window.addEventListener('online', onOnline);
      window.addEventListener('offline', onOffline);
      this.destroyRef.onDestroy(() => {
        window.removeEventListener('online', onOnline);
        window.removeEventListener('offline', onOffline);
      });
    }
  }

  private canStore(userId: string, version: number): boolean {
    return version === this.storageVersion && this.session.user()?.id === userId && this.session.hasOfflineAccess();
  }

  async hydrateIndex(userId: string): Promise<void> {
    const version = this.storageVersion;
    try {
      const request = ++this.hydration;
      const [pkgs, queue, issues] = await Promise.all([
        this.listPackagesForUser(userId),
        this.listPendingActions(userId),
        this.queue.issues(userId),
      ]);
      if (!this.canStore(userId, version) || request !== this.hydration) return;
      this.issues.set((Object.keys(issues) as SyncIssue[]).map(status => ({ status, count: issues[status]! })));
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
  ): Promise<StoredOfflinePackage | null> {
    const version = this.storageVersion;
    if (!this.canStore(userId, version)) return null;
    const manifest = await firstValueFrom(this.fetchCourseManifest(courseId));
    if (manifest.courseId !== courseId || !this.canStore(userId, version)) return null;

    const entry = await this.packages.save(userId, manifest, () => this.canStore(userId, version), completedLessonIds);
    if (!entry || !this.canStore(userId, version)) return null;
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
    const version = this.storageVersion;
    if (!this.canStore(userId, version)) return null;
    const existing = await this.getPackageByCourseId(userId, courseId);
    if (!this.canStore(userId, version)) return null;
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
      } catch (error) {
        if (!this.canStore(userId, version)) return null;
        const failure = normalizeHttpError(error);
        if (failure.status === HttpStatus.Forbidden && failure.code === COURSE_ACCESS_DENIED) {
          await this.deletePackage(userId, courseId);
          return null;
        }
        // A transient failure does not invalidate a previously downloaded course.
        return existing;
      } finally {
        if (version === this.storageVersion) {
          this.inFlightDownloads.delete(key);
          this.syncingCourseIds.update((prev) => {
            const next = new Set(prev);
            next.delete(courseId);
            return next;
          });
        }
      }
    })();

    this.inFlightDownloads.set(key, promise);
    return promise;
  }

  // A filtered or paginated result never authorizes deletion of other downloads.
  async autoSyncCatalogCourses(userId: string, visibleCourses: readonly PublicCourseCardDto[]): Promise<void> {
    const version = this.storageVersion;
    for (const course of visibleCourses) {
      if (!this.isOnline() || !this.canStore(userId, version)) break;
      try {
        await this.ensureCourseAutoCached(userId, course.id);
      } catch {
        // A storage error on one package must not interrupt refreshes of the remaining courses.
      }
    }
  }

  getPackageByCourseId(userId: string, courseId: string): Promise<StoredOfflinePackage | null> {
    return this.packages.get(userId, courseId);
  }

  async getPackageBySlug(userId: string, slug: string): Promise<StoredOfflinePackage | null> {
    const packages = await this.listPackagesForUser(userId);
    const normalized = slug.trim().toLowerCase();
    return packages.find((p) => p.manifest.courseSlug.toLowerCase() === normalized) ?? null;
  }

  listPackagesForUser(userId: string): Promise<readonly StoredOfflinePackage[]> {
    return this.packages.list(userId);
  }

  async deletePackage(userId: string, courseId: string): Promise<void> {
    const version = this.storageVersion;
    await this.queue.settle(userId, () => this.canStore(userId, version), [], courseId);
    if (this.canStore(userId, version)) await this.hydrateIndex(userId);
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
    const version = this.storageVersion;
    const current = () => this.canStore(userId, version);
    try {
      const saved = await this.queue.save(userId, lessonId, payload, activeDurationSec, current);
      if (!saved) throw new Error('Offline progress could not be committed');
      if (current()) this.storageFailed.set(false);
    } catch (error) {
      if (current()) this.storageFailed.set(true);
      throw error;
    }
    if (!current()) return;
    const pending = await this.queue.list(userId);
    if (current()) this.pendingSyncCount.set(pending.length);
  }

  listPendingActions(userId: string): Promise<readonly OfflineQueuedAction[]> {
    return this.queue.list(userId);
  }

  syncPendingActions(userId: string): Promise<OfflineSyncBatchResponse | null> {
    const version = this.storageVersion;
    const generation = this.session.sessionGeneration();
    const current = () => this.canStore(userId, version) && generation === this.session.sessionGeneration()
      && this.session.mode() === 'online';
    if (!this.isOnline()) return Promise.resolve(null);
    return this.sync.sync(userId, current, batch => this.postSyncBatch(batch), () => this.hydrateIndex(userId));
  }

  async dismissIssues(): Promise<void> {
    const userId = this.session.user()?.id;
    const version = this.storageVersion;
    if (!userId) return;
    await this.queue.dismiss(userId, () => this.canStore(userId, version));
    if (this.canStore(userId, version)) await this.hydrateIndex(userId);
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
    this.storageVersion++;
    this.inFlightDownloads.clear();
    this.syncingCourseIds.set(new Set());
    this.downloadedCourseIds.set(new Set());
    this.pendingSyncCount.set(0);
    this.sync.reset();
    this.storageFailed.set(false);
    this.issues.set([]);
    await this.db.clear().catch(() => this.storageFailed.set(true));
  }

  private async putCacheRecord<T>(key: string, value: T): Promise<void> {
    const version = this.storageVersion;
    const userId = this.session.user()?.id;
    if (!userId) return;
    await this.db.write(() => this.canStore(userId, version), (_packages, _actions, cache) => {
      cache.put({ key, value, updatedAtUtc: new Date().toISOString() });
    }).catch(() => undefined); // A quota error must not break online navigation.
  }

  private async getCacheRecord<T>(key: string): Promise<T | null> {
    const record = await this.db.read(STORE_CABINET_CACHE, store => store.get(key)).catch(() => null);
    return record?.value ?? null;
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
