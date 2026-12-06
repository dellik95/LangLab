import { DatePipe } from '@angular/common';
import { Component, computed, inject, OnInit, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import {
  OfflineLessonPackageDto,
  OfflineQueuedAction,
  OfflineStorageService,
  OfflineSyncBatchResponse,
  StoredOfflinePackage,
} from '../../core/offline/offline-storage.service';
import { SessionStore } from '../../core/session/session.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiPageHeader,
  UiStatCard,
} from '../../shared/ui';
import { CatalogApiService } from '../catalog/catalog-api.service';

@Component({
  selector: 'll-offline-courses-page',
  imports: [
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    UiPageHeader,
    UiStatCard,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'m4.offlineTitle' | t"
        [subtitle]="'m4.offlineSubtitle' | t"
      >
        <ll-icon headerIcon name="download" [size]="22" />
        <div headerActions class="flex items-center gap-2">
          <ll-badge [tone]="offline.isOnline() ? 'success' : 'warning'" [dot]="true">
            {{ (offline.isOnline() ? 'm4.statusOnline' : 'm4.statusOffline') | t }}
          </ll-badge>
          <ll-button
            size="sm"
            variant="primary"
            [loading]="syncing()"
            [disabled]="pendingActions().length === 0 || !offline.isOnline()"
            (clicked)="syncQueue()"
          >
            <ll-icon name="refresh" [size]="14" />
            {{ 'm4.syncNowBtn' | t }} ({{ pendingActions().length }})
          </ll-button>
        </div>
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <!-- KPI Row -->
      <div class="grid gap-4 sm:grid-cols-3">
        <ll-stat-card [value]="packages().length" [label]="'m4.downloadedCoursesKpi' | t" tone="primary">
          <ll-icon statIcon name="download" [size]="20" />
        </ll-stat-card>
        <ll-stat-card [value]="totalCachedLessons()" [label]="'m4.cachedLessonsKpi' | t" tone="success">
          <ll-icon statIcon name="book-open" [size]="20" />
        </ll-stat-card>
        <ll-stat-card [value]="pendingActions().length" [label]="'m4.pendingQueueKpi' | t" tone="warm">
          <ll-icon statIcon name="clock" [size]="20" />
        </ll-stat-card>
      </div>

      <!-- Last Sync Report -->
      @if (lastSyncReport(); as rep) {
        <ll-card>
          <div class="space-y-2.5 text-xs">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <span class="font-extrabold text-sm text-[var(--color-text-primary)]">{{ 'm4.lastSyncReportTitle' | t }}</span>
              <div class="flex items-center gap-2">
                <ll-badge tone="success">Applied: {{ rep.appliedCount }}</ll-badge>
                <ll-badge tone="neutral">Duplicate: {{ rep.duplicateCount }}</ll-badge>
                <ll-badge [tone]="rep.rejectedCount > 0 ? 'warning' : 'neutral'">Rejected: {{ rep.rejectedCount }}</ll-badge>
              </div>
            </div>
            @if (lastReplayedActions().length > 0) {
              <ll-button size="sm" variant="secondary" [loading]="syncing()" (clicked)="replayLastBatchForIdempotencyCheck()">
                <ll-icon name="rotate-ccw" [size]="13" />
                {{ 'm4.replayIdempotencyBtn' | t }}
              </ll-button>
            }
          </div>
        </ll-card>
      }

      <!-- Downloaded Offline Packages (IndexedDB) -->
      <ll-card>
        <div class="space-y-4">
          <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="layers" [size]="17" class="text-[var(--color-primary)]" />
            {{ 'm4.downloadedPackagesTitle' | t }}
          </h2>

          <div class="space-y-3">
            @for (pkg of packages(); track pkg.storageKey) {
              <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-4 space-y-3">
                <div class="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <div class="flex flex-wrap items-center gap-2">
                      <span class="font-extrabold text-sm text-[var(--color-text-primary)]">{{ pkg.manifest.courseTitle }}</span>
                      <ll-badge tone="primary">{{ pkg.manifest.levelCode }}</ll-badge>
                      <ll-badge tone="neutral">v{{ pkg.manifest.manifestVersion }}</ll-badge>
                    </div>
                    <div class="text-[11px] font-mono text-[var(--color-text-muted)] mt-0.5">
                      SHA-256: {{ pkg.manifest.checksumSha256.slice(0, 20) }}... · {{ pkg.downloadedAtUtc | date: 'short' }}
                    </div>
                  </div>
                  <ll-button size="sm" variant="ghost" (clicked)="removePackage(pkg.courseId)">
                    <ll-icon name="trash" [size]="14" />
                  </ll-button>
                </div>

                <div class="grid gap-2 sm:grid-cols-2">
                  @for (lesson of pkg.manifest.lessons.slice(0, 6); track lesson.lessonId) {
                    <div class="flex items-center justify-between gap-2 rounded-lg border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-2 text-xs">
                      <button
                        type="button"
                        class="text-left font-semibold text-[var(--color-text-primary)] hover:text-[var(--color-primary)] truncate cursor-pointer"
                        (click)="openOfflineLesson(lesson)"
                      >
                        {{ lesson.title }}
                      </button>
                      <ll-button size="sm" variant="secondary" (clicked)="queueOfflineCompletion(lesson)">
                        <ll-icon name="check" [size]="12" />
                        {{ 'm4.markOfflineDoneBtn' | t }}
                      </ll-button>
                    </div>
                  }
                </div>
              </div>
            } @empty {
              <p class="py-4 text-center text-xs text-[var(--color-text-muted)]">
                {{ 'm4.noOfflinePackagesHint' | t }}
              </p>
            }
          </div>
        </div>
      </ll-card>

      <!-- Offline Lesson Reader Drawer (reads 100% from IndexedDB, zero network required!) -->
      @if (activeOfflineLesson(); as ol) {
        <ll-card>
          <div class="space-y-3">
            <div class="flex items-center justify-between gap-2">
              <div class="flex items-center gap-2">
                <ll-badge tone="success">IndexedDB Offline Reader</ll-badge>
                <h3 class="text-base font-extrabold text-[var(--color-text-primary)]">{{ ol.title }}</h3>
              </div>
              <ll-button size="sm" variant="ghost" (clicked)="activeOfflineLesson.set(null)">
                <ll-icon name="x" [size]="14" />
              </ll-button>
            </div>
            <p class="text-xs text-[var(--color-text-secondary)]">{{ ol.summary }}</p>
            @if (ol.theoryText) {
              <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3.5 text-sm whitespace-pre-line">
                {{ ol.theoryText }}
              </div>
            }
          </div>
        </ll-card>
      }

      <!-- Available Catalog Courses to Download -->
      <ll-card>
        <div class="space-y-4">
          <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="book-open" [size]="17" class="text-[var(--color-primary)]" />
            {{ 'm4.availableForOfflineTitle' | t }}
          </h2>
          <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            @for (course of catalogCourses(); track course.id) {
              <div class="rounded-xl border border-[var(--color-border)] p-3.5 flex flex-col justify-between gap-3">
                <div class="space-y-1">
                  <div class="flex items-center justify-between gap-2">
                    <ll-badge tone="primary">CEFR {{ course.levelCode }}</ll-badge>
                    <span class="text-[11px] text-[var(--color-text-muted)]">{{ course.lessonCount }} {{ 'progress.lessonsShort' | t }}</span>
                  </div>
                  <div class="font-bold text-sm text-[var(--color-text-primary)]">{{ course.title }}</div>
                </div>
                <ll-button
                  size="sm"
                  [variant]="isDownloaded(course.id) ? 'secondary' : 'primary'"
                  [loading]="downloadingCourseId() === course.id"
                  (clicked)="downloadCourse(course.id)"
                >
                  <ll-icon name="download" [size]="14" />
                  {{ (isDownloaded(course.id) ? 'm4.redownloadBtn' : 'm4.downloadOfflineBtn') | t }}
                </ll-button>
              </div>
            }
          </div>
        </div>
      </ll-card>
    </section>
  `,
})
export class OfflineCoursesPage implements OnInit {
  protected readonly offline = inject(OfflineStorageService);
  private readonly catalogApi = inject(CatalogApiService);
  private readonly session = inject(SessionStore);

  protected readonly packages = signal<readonly StoredOfflinePackage[]>([]);
  protected readonly pendingActions = signal<readonly OfflineQueuedAction[]>([]);
  protected readonly lastReplayedActions = signal<readonly OfflineQueuedAction[]>([]);
  protected readonly lastSyncReport = signal<OfflineSyncBatchResponse | null>(null);
  protected readonly activeOfflineLesson = signal<OfflineLessonPackageDto | null>(null);
  protected readonly downloadingCourseId = signal<string | null>(null);
  protected readonly syncing = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  private readonly coursesResource = resource({
    loader: () =>
      firstValueFrom(
        this.catalogApi.queryCourses({
          search: null,
          targetLanguage: this.session.user()?.activeTargetLanguage ?? 'es',
          instructionLocale: null,
          levelCode: null,
          page: 1,
          pageSize: 30,
        }),
      ),
  });

  protected readonly catalogCourses = computed(() => this.coursesResource.value()?.items ?? []);
  protected readonly totalCachedLessons = computed(() =>
    this.packages().reduce((sum, p) => sum + p.manifest.lessons.length, 0),
  );

  ngOnInit(): void {
    void this.refreshLocalState();
  }

  protected isDownloaded(courseId: string): boolean {
    return this.packages().some((p) => p.courseId === courseId);
  }

  private async refreshLocalState(): Promise<void> {
    const userId = this.session.user()?.id;
    if (!userId) return;
    const [pkgs, queue] = await Promise.all([
      this.offline.listPackagesForUser(userId),
      this.offline.listPendingActions(userId),
    ]);
    this.packages.set(pkgs);
    this.pendingActions.set(queue);
  }

  protected async downloadCourse(courseId: string): Promise<void> {
    const userId = this.session.user()?.id;
    if (!userId) return;
    this.downloadingCourseId.set(courseId);
    this.feedback.set(null);
    try {
      const stored = await this.offline.downloadAndStoreCourse(userId, courseId);
      await this.refreshLocalState();
      this.feedbackTone.set('success');
      this.feedback.set(
        `Курс «${stored.manifest.courseTitle}» завантажено в IndexedDB (${stored.manifest.lessons.length} уроків, SHA-256 перевірено).`,
      );
    } catch (err: unknown) {
      const httpErr = err as { detail?: string; error?: { detail?: string }; message?: string };
      this.feedbackTone.set('error');
      this.feedback.set(httpErr?.detail ?? httpErr?.error?.detail ?? httpErr?.message ?? 'Offline download failed.');
    } finally {
      this.downloadingCourseId.set(null);
    }
  }

  protected async removePackage(courseId: string): Promise<void> {
    const userId = this.session.user()?.id;
    if (!userId) return;
    await this.offline.deletePackage(userId, courseId);
    await this.refreshLocalState();
  }

  protected openOfflineLesson(lesson: OfflineLessonPackageDto): void {
    this.activeOfflineLesson.set(lesson);
  }

  protected async queueOfflineCompletion(lesson: OfflineLessonPackageDto): Promise<void> {
    const userId = this.session.user()?.id;
    if (!userId) return;
    const eventId = `off-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
    await this.offline.enqueueAction({
      clientEventId: eventId,
      userId,
      lessonId: lesson.lessonId,
      lessonTitle: lesson.title,
      kind: 'lesson_progress',
      progressPercent: 100,
      isCompleted: true,
      activeDurationSec: 120,
      expectedRevisionNumber: lesson.revisionNumber,
      occurredAtUtc: new Date().toISOString(),
    });
    await this.refreshLocalState();
    this.feedbackTone.set('info');
    this.feedback.set(`Прогрес уроку «${lesson.title}» додано в локальну чергу синхронізації (${eventId}).`);
  }

  protected async syncQueue(): Promise<void> {
    const actions = this.pendingActions();
    if (actions.length === 0) return;
    this.syncing.set(true);
    this.feedback.set(null);
    try {
      const report = await firstValueFrom(this.offline.postSyncBatch(actions));
      this.lastSyncReport.set(report);
      this.lastReplayedActions.set(actions);
      await this.offline.removePendingActions(actions.map((a) => a.clientEventId));
      await this.refreshLocalState();
      this.feedbackTone.set('success');
      this.feedback.set(
        `Синхронізацію завершено: Applied ${report.appliedCount}, Duplicate ${report.duplicateCount}, Rejected ${report.rejectedCount}.`,
      );
    } catch (err: unknown) {
      const httpErr = err as { detail?: string; error?: { detail?: string }; message?: string };
      this.feedbackTone.set('error');
      this.feedback.set(httpErr?.detail ?? httpErr?.error?.detail ?? httpErr?.message ?? 'Sync failed.');
    } finally {
      this.syncing.set(false);
    }
  }

  protected async replayLastBatchForIdempotencyCheck(): Promise<void> {
    const actions = this.lastReplayedActions();
    if (actions.length === 0) return;
    this.syncing.set(true);
    try {
      const report = await firstValueFrom(this.offline.postSyncBatch(actions));
      this.lastSyncReport.set(report);
      this.feedbackTone.set('success');
      this.feedback.set(
        `Повторна ідемпотентна синхронізація: Applied ${report.appliedCount}, Duplicate ${report.duplicateCount}.`,
      );
    } finally {
      this.syncing.set(false);
    }
  }
}
