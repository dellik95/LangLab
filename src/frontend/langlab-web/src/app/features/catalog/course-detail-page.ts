import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject, linkedSignal, resource, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { ENTITLEMENT_KEYS, SessionStore } from '../../core/session/session.store';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiLink, UiStateBox } from '../../shared/ui';
import { CatalogApiService } from './catalog-api.service';

@Component({
  selector: 'll-course-detail-page',
  imports: [NgOptimizedImage, ThemeImagePipe, TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiLink, UiStateBox],
  templateUrl: './course-detail-page.html',
})
export class CourseDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(CatalogApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly session = inject(SessionStore);
  protected readonly offlineStorage = inject(OfflineStorageService);

  protected readonly offlineFeatureKey = ENTITLEMENT_KEYS.mobileOffline;
  protected readonly slug = signal(this.route.snapshot.paramMap.get('slug') ?? '');
  protected readonly savingOffline = signal(false);
  protected readonly offlineNotice = signal<string | null>(null);
  protected readonly offlineError = signal<string | null>(null);
  protected readonly loadedFromOfflineCache = signal(false);

  protected readonly courseResource = resource({
    params: () => ({ slug: this.slug(), isOnline: this.offlineStorage.isOnline() }),
    loader: async ({ params }) => {
      const loadOffline = async () => {
        const userId = this.session.user()?.id;
        if (!userId || !this.session.hasOfflineAccess()) return null;
        const pkg = await this.offlineStorage.getPackageBySlug(userId, params.slug);
        if (!pkg) return null;
        this.loadedFromOfflineCache.set(true);
        return this.offlineStorage.buildCourseDetailFromPackage(pkg);
      };

      if (!params.isOnline) {
        const cached = await loadOffline();
        if (cached) return cached;
      }

      try {
        const detail = await firstValueFrom(this.api.getCourseBySlug(params.slug));
        this.loadedFromOfflineCache.set(false);
        return detail;
      } catch (err) {
        const cached = await loadOffline();
        if (cached) return cached;
        throw err;
      }
    },
  });

  protected readonly progressResource = resource({
    params: () => ({
      slug: this.session.isAuthenticated() ? this.slug() : '',
      isOnline: this.offlineStorage.isOnline(),
    }),
    loader: async ({ params }) => {
      if (!params.slug) return null;

      const loadOfflineProgress = async () => {
        const userId = this.session.user()?.id;
        if (!userId || !this.session.hasOfflineAccess()) return null;
        const pkg = await this.offlineStorage.getPackageBySlug(userId, params.slug);
        return pkg ? this.offlineStorage.buildCourseProgressFromPackage(pkg) : null;
      };

      if (!params.isOnline) {
        return loadOfflineProgress();
      }

      try {
        return await firstValueFrom(this.api.getCourseProgress(params.slug));
      } catch {
        return loadOfflineProgress();
      }
    },
  });

  protected readonly course = computed(() => this.courseResource.value() ?? null);
  protected readonly courseProgress = computed(() => this.progressResource.value() ?? null);
  protected readonly isOfflineDownloaded = computed(() => {
    const id = this.course()?.id;
    return Boolean(id && this.offlineStorage.downloadedCourseIds().has(id));
  });
  protected readonly completedIds = computed(
    () => new Set<string>(this.courseProgress()?.completedLessonIds ?? []),
  );
  protected readonly totalLessons = computed(() =>
    (this.course()?.modules ?? []).reduce((acc, m) => acc + m.lessons.length, 0),
  );

  protected isLessonCompleted(lessonId: string): boolean {
    return this.completedIds().has(lessonId);
  }

  protected async saveCourseOffline(): Promise<void> {
    const currentCourse = this.course();
    const userId = this.session.user()?.id;
    if (!currentCourse || !userId || !this.session.hasOfflineAccess() || this.savingOffline()) {
      return;
    }

    this.savingOffline.set(true);
    this.offlineNotice.set(null);
    this.offlineError.set(null);
    try {
      await this.offlineStorage.downloadAndStoreCourse(
        userId,
        currentCourse.id,
        this.courseProgress()?.completedLessonIds,
      );
      this.offlineNotice.set(this.i18n.translate('m4.offlineSavedNotice'));
    } catch (err: unknown) {
      const e = err as { detail?: string; error?: { detail?: string }; message?: string };
      this.offlineError.set(
        e?.detail ?? e?.error?.detail ?? e?.message ?? this.i18n.translate('common.errorGeneric'),
      );
    } finally {
      this.savingOffline.set(false);
    }
  }

  protected async removeCourseOffline(): Promise<void> {
    const currentCourse = this.course();
    const userId = this.session.user()?.id;
    if (!currentCourse || !userId || this.savingOffline()) {
      return;
    }

    this.offlineNotice.set(null);
    this.offlineError.set(null);
    await this.offlineStorage.deletePackage(userId, currentCourse.id);
    this.offlineNotice.set(this.i18n.translate('m4.offlineRemovedNotice'));
  }

  protected readonly resumeTarget = computed<{ moduleId: string; lessonId: string; isStarted: boolean } | null>(() => {
    const modules = this.course()?.modules ?? [];
    const completed = this.completedIds();
    const prog = this.courseProgress();
    const isStarted = Boolean(prog && (prog.completedLessons > 0 || prog.progressPercent > 0));

    for (const mod of modules) {
      const nextLesson = mod.lessons.find((l) => !completed.has(l.id));
      if (nextLesson) {
        return { moduleId: mod.id, lessonId: nextLesson.id, isStarted };
      }
    }

    const lastMod = modules[modules.length - 1];
    const lastLesson = lastMod?.lessons[lastMod.lessons.length - 1];
    if (lastMod && lastLesson) {
      return { moduleId: lastMod.id, lessonId: lastLesson.id, isStarted };
    }
    return null;
  });

  protected readonly selectedModuleId = linkedSignal<string | null>(
    () => this.resumeTarget()?.moduleId ?? this.course()?.modules[0]?.id ?? null,
  );

  protected readonly selectedModule = computed(() => {
    const modules = this.course()?.modules ?? [];
    const activeId = this.selectedModuleId();
    return modules.find((m) => m.id === activeId) ?? modules[0] ?? null;
  });
}
