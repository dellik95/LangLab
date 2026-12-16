import { PublishedCoursesApiService } from '../../core/content/published-courses-api.service';
import type { PublicSyllabusLessonDto, PublicSyllabusModuleDto } from '../../core/content/course.models';
import { NgOptimizedImage } from '@angular/common';
import { Component, computed, effect, inject, linkedSignal, resource } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { canUseOfflineFallback, readCatalogResponse } from './catalog-query';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { matchesAnyGoal } from '../../core/learning/goal-matching';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { injectCatalogGoals } from './catalog-goals';
import { ENTITLEMENT_KEYS, SessionStore } from '../../core/session/session.store';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import { UiBadge, UiCard, UiIcon, UiLink, UiStateBox } from '../../shared/ui';

@Component({
  selector: 'll-course-detail-page',
  imports: [NgOptimizedImage, ThemeImagePipe, TranslatePipe, UiBadge, UiCard, UiIcon, UiLink, UiStateBox],
  templateUrl: './course-detail-page.html',
})
export class CourseDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(PublishedCoursesApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly session = inject(SessionStore);
  protected readonly offlineStorage = inject(OfflineStorageService);

  protected readonly offlineFeatureKey = ENTITLEMENT_KEYS.mobileOffline;
  private readonly routeParams = toSignal(this.route.paramMap, { initialValue: this.route.snapshot.paramMap });
  private readonly request = computed(() => ({
    slug: this.routeParams().get('slug') ?? '',
    locale: this.i18n.locale(),
    isOnline: this.offlineStorage.isOnline(),
    owner: this.session.learningContext(),
    offlineOwner: this.session.hasOfflineAccess() ? this.session.user()?.id : undefined,
  }));

  protected readonly courseResource = resource({
    params: this.request,
    loader: async ({ params, abortSignal }) => {
      const cached = async () => {
        if (!params.offlineOwner) return null;
        const pkg = await this.offlineStorage.getPackageBySlug(params.offlineOwner, params.slug);
        abortSignal.throwIfAborted();
        return pkg ? { detail: this.offlineStorage.buildCourseDetailFromPackage(pkg), cached: true } : null;
      };
      if (!params.isOnline) {
        const result = await cached();
        if (result) return result;
      }
      try {
        const detail = await readCatalogResponse(this.api.getCourseBySlug(params.slug), abortSignal);
        return { detail, cached: false };
      } catch (error) {
        abortSignal.throwIfAborted();
        if (!canUseOfflineFallback(error)) throw error;
        const result = await cached();
        if (!result) throw error;
        return result;
      }
    },
  });

  protected readonly progressResource = resource({
    params: () => this.session.isAuthenticated() ? this.request() : undefined,
    loader: async ({ params, abortSignal }) => {
      if (params.isOnline) {
        try {
          return await readCatalogResponse(this.api.getCourseProgress(params.slug), abortSignal);
        } catch (error) {
          abortSignal.throwIfAborted();
          if (!canUseOfflineFallback(error)) throw error;
        }
      }
      if (!params.offlineOwner) return null;
      const pkg = await this.offlineStorage.getPackageBySlug(params.offlineOwner, params.slug);
      abortSignal.throwIfAborted();
      return pkg ? this.offlineStorage.buildCourseProgressFromPackage(pkg) : null;
    },
  });

  private readonly result = computed(() => this.courseResource.hasValue() ? this.courseResource.value() : null);
  protected readonly loadedFromOfflineCache = computed(() => this.result()?.cached ?? false);
  protected readonly course = computed(() => this.result()?.detail ?? null);
  protected readonly courseProgress = computed(() => this.progressResource.hasValue() ? this.progressResource.value() : null);
  protected readonly isOfflineDownloaded = computed(() => {
    const id = this.course()?.id;
    return Boolean(id && this.offlineStorage.downloadedCourseIds().has(id));
  });
  protected readonly isAutoCaching = computed(() => {
    const id = this.course()?.id;
    return Boolean(id && this.offlineStorage.syncingCourseIds().has(id));
  });
  protected readonly completedIds = computed(
    () => new Set<string>(this.courseProgress()?.completedLessonIds ?? []),
  );
  protected readonly totalLessons = computed(() =>
    (this.course()?.modules ?? []).reduce((acc, m) => acc + m.lessons.length, 0),
  );

  constructor() {
    // Automatically cache & keep this course fresh offline for Pro/Premium users
    effect(() => {
      const currentCourse = this.course();
      const userId = this.session.user()?.id;
      const online = this.offlineStorage.isOnline();
      const hasOffline = this.session.hasOfflineAccess();
      const completed = this.courseProgress()?.completedLessonIds;
      if (!currentCourse || !userId || !online || !hasOffline) {
        return;
      }
      void this.offlineStorage.ensureCourseAutoCached(userId, currentCourse.id, completed);
    });
  }

  protected readonly userGoals = injectCatalogGoals();

  protected isLessonCompleted(lessonId: string): boolean {
    return this.completedIds().has(lessonId);
  }

  protected isModuleGoalMatch(mod: PublicSyllabusModuleDto): boolean {
    const goals = this.userGoals();
    if (goals.length === 0) return false;
    return matchesAnyGoal(`${mod.title} ${mod.summary ?? ''}`, goals);
  }

  protected isLessonGoalMatch(lesson: PublicSyllabusLessonDto, mod: PublicSyllabusModuleDto): boolean {
    const goals = this.userGoals();
    if (goals.length === 0) return false;
    return matchesAnyGoal(`${lesson.title} ${lesson.summary ?? ''}`, goals)
      || matchesAnyGoal(`${mod.title} ${mod.summary ?? ''}`, goals);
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
