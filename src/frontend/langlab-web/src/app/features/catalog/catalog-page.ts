import { NgOptimizedImage } from '@angular/common';
import { Component, computed, effect, inject, resource, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { getGoalLabelKey } from '../../core/learning/goal-matching';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { ProfileApiService } from '../../core/profile/profile-api.service';
import { CourseProgressItemDto } from '../../core/progress/progress.models';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import {
  BadgeTone,
  CourseCardData,
  PillOption,
  TargetLanguageSelector,
  UiAlert,
  UiBadge,
  UiButton,
  UiCourseCard,
  UiIcon,
  UiPillFilter,
  UiStateBox,
} from '../../shared/ui';
import { CatalogApiService } from './catalog-api.service';

const CATALOG_PAGE_SIZE = 12;
const COURSE_LEVELS = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'] as const;

interface UpcomingCoursePreview {
  readonly levelCode: string;
  readonly tone: BadgeTone;
  readonly titleKey: string;
  readonly descKey: string;
  readonly lessons: number;
  readonly hours: number;
  readonly coverUrl: string;
}

const UPCOMING_COURSES: readonly UpcomingCoursePreview[] = [
  {
    levelCode: 'B1',
    tone: 'sky',
    titleKey: 'catalog.upcomingB1Title',
    descKey: 'landing.levelB1',
    lessons: 20,
    hours: 7,
    coverUrl: '/images/onboarding-arch.jpg',
  },
  {
    levelCode: 'B2',
    tone: 'rose',
    titleKey: 'catalog.upcomingB2Title',
    descKey: 'landing.levelB2',
    lessons: 22,
    hours: 8,
    coverUrl: '/images/auth-tower.jpg',
  },
  {
    levelCode: 'C1',
    tone: 'primary',
    titleKey: 'catalog.upcomingC1Title',
    descKey: 'landing.levelC1',
    lessons: 24,
    hours: 9,
    coverUrl: '/images/course-cover-spain.jpg',
  },
  {
    levelCode: 'C2',
    tone: 'primary',
    titleKey: 'catalog.upcomingC2Title',
    descKey: 'landing.levelC2',
    lessons: 24,
    hours: 10,
    coverUrl: '/images/onboarding-arch.jpg',
  },
];

@Component({
  selector: 'll-catalog-page',
  imports: [
    NgOptimizedImage,
    TargetLanguageSelector,
    ThemeImagePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCourseCard,
    UiIcon,
    UiPillFilter,
    UiStateBox,
  ],
  templateUrl: './catalog-page.html',
})
export class CatalogPage {
  private readonly api = inject(CatalogApiService);
  private readonly profileApi = inject(ProfileApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18nStore);
  protected readonly session = inject(SessionStore);
  private readonly progressStore = inject(StudentProgressStore);
  protected readonly offlineStorage = inject(OfflineStorageService);
  protected readonly goalLabelKey = getGoalLabelKey;
  protected readonly userGoals = signal<readonly string[]>([]);

  private readonly queryParamMap = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  protected readonly isPublicPreview = Boolean(this.route.snapshot.data['publicPreview']);

  protected readonly searchText = signal(this.route.snapshot.queryParamMap.get('q') ?? '');
  protected readonly selectedLevel = signal(this.route.snapshot.queryParamMap.get('level') ?? '');
  protected readonly selectedProgram = signal(this.route.snapshot.queryParamMap.get('program') ?? '');
  protected readonly selectedLanguage = signal(this.route.snapshot.queryParamMap.get('language') ?? '');
  protected readonly page = signal(Math.max(1, Number(this.route.snapshot.queryParamMap.get('page')) || 1));
  protected readonly viewMode = signal<'grid' | 'list'>('grid');
  protected readonly offlineOnly = signal(false);
  protected readonly loadedFromOfflineCache = signal(false);
  private readonly discoveredPrograms = signal<readonly string[]>([]);

  constructor() {
    // Keep search filter synchronized when user submits a search from the top header bar
    effect(() => {
      const q = this.queryParamMap().get('q') ?? '';
      if (q !== this.searchText()) {
        this.searchText.set(q);
        this.page.set(1);
      }
    });
    // Load active courses progress so started courses can resume directly where the learner left off
    effect(() => {
      const user = this.session.user();
      if (user && !this.isPublicPreview && this.progressStore.activeCourses().length === 0) {
        void this.progressStore.loadDashboard(user.activeTargetLanguage);
      }
      if (user && !this.isPublicPreview && this.offlineStorage.isOnline()) {
        this.profileApi.getProfile().subscribe({
          next: (p) => this.userGoals.set(p.activeLanguageProfile?.goals ?? []),
          error: () => this.userGoals.set([]),
        });
      }
    });
  }

  protected readonly guestPreviewMode = computed(
    () => this.isPublicPreview && !this.session.isAuthenticated(),
  );

  private readonly activeCourseProgressBySlug = computed(() => {
    const map = new Map<string, CourseProgressItemDto>();
    for (const item of this.progressStore.activeCourses()) {
      map.set(item.slug, item);
    }
    return map;
  });

  protected courseLink(course: CourseCardData): string | readonly unknown[] {
    return this.isPublicPreview ? ['/courses', course.slug] : ['/app/courses', course.slug];
  }

  protected courseCtaLink(course: CourseCardData): string | readonly unknown[] {
    if (this.session.isAuthenticated()) {
      const active = this.activeCourseProgressBySlug().get(course.slug);
      if (active && active.nextLessonId && (active.progressPercent > 0 || active.lastActivityAtUtc)) {
        return ['/app/lessons', active.nextLessonId];
      }
    }
    return this.courseLink(course);
  }

  protected courseCtaLabel(course: CourseCardData): string | null {
    if (!this.session.isAuthenticated()) {
      return null;
    }
    const active = this.activeCourseProgressBySlug().get(course.slug);
    if (active && active.nextLessonId && (active.progressPercent > 0 || active.lastActivityAtUtc)) {
      return this.i18n.translate('catalog.continueCourse');
    }
    return null;
  }

  protected courseProgressPercent(course: CourseCardData): number | null {
    if (!this.session.isAuthenticated()) {
      return null;
    }
    const active = this.activeCourseProgressBySlug().get(course.slug);
    return active && active.progressPercent > 0 ? active.progressPercent : null;
  }

  protected readonly levelOptions = computed<readonly PillOption[]>(() => [
    { value: '', label: this.i18n.translate('catalog.allLevels') },
    ...COURSE_LEVELS.map((level) => ({ value: level, label: level })),
  ]);

  protected readonly programOptions = computed<readonly PillOption[]>(() => {
    const programs = this.discoveredPrograms();
    if (programs.length === 0) {
      return [];
    }
    return [
      { value: '', label: this.i18n.translate('catalog.allPrograms') },
      ...programs.map((program) => ({ value: program, label: program })),
    ];
  });

  protected readonly upcomingCourses = computed(() => {
    const publishedLevels = new Set(this.items().map((c) => c.levelCode.toUpperCase()));
    return UPCOMING_COURSES.filter((up) => !publishedLevels.has(up.levelCode.toUpperCase()));
  });

  protected readonly coursesResource = resource({
    params: () => ({
      search: this.searchText().trim() || null,
      targetLanguage: this.selectedLanguage().trim() || null,
      instructionLocale: null,
      levelCode: this.selectedLevel().trim() || null,
      program: this.selectedProgram().trim() || null,
      locale: this.i18n.locale(),
      page: this.page(),
      pageSize: CATALOG_PAGE_SIZE,
      isOnline: this.offlineStorage.isOnline(),
    }),
    loader: async ({ params }) => {
      const loadOfflineFallback = async () => {
        const userId = this.session.user()?.id;
        if (!userId || !this.session.hasOfflineAccess()) {
          return null;
        }
        const pkgs = await this.offlineStorage.listPackagesForUser(userId);
        let cards = this.offlineStorage.buildCatalogCardsFromPackages(pkgs);
        if (params.search) {
          const needle = params.search.toLowerCase();
          cards = cards.filter(
            (c) =>
              c.title.toLowerCase().includes(needle) ||
              c.summary.toLowerCase().includes(needle) ||
              (c.program ?? '').toLowerCase().includes(needle),
          );
        }
        if (params.levelCode) {
          cards = cards.filter((c) => c.levelCode.toUpperCase() === params.levelCode!.toUpperCase());
        }
        if (params.program) {
          cards = cards.filter(
            (c) => (c.program ?? '').toLowerCase() === params.program!.toLowerCase(),
          );
        }
        if (params.targetLanguage) {
          cards = cards.filter(
            (c) => c.targetLanguage.toLowerCase() === params.targetLanguage!.toLowerCase(),
          );
        }
        this.loadedFromOfflineCache.set(true);
        return {
          items: cards,
          page: 1,
          pageSize: CATALOG_PAGE_SIZE,
          totalCount: cards.length,
          totalPages: 1,
        };
      };

      if (!params.isOnline) {
        const fallback = await loadOfflineFallback();
        if (fallback) return fallback;
      }

      try {
        const res = await firstValueFrom(
          this.api.queryCourses({
            search: params.search,
            targetLanguage: params.targetLanguage,
            instructionLocale: params.instructionLocale,
            levelCode: params.levelCode,
            program: params.program,
            page: params.page,
            pageSize: params.pageSize,
          }),
        );
        this.loadedFromOfflineCache.set(false);

        const nextPrograms = Array.from(
          new Set(
            res.items
              .map((c) => c.program?.trim())
              .filter((p): p is string => Boolean(p && p.length > 0)),
          ),
        );
        if (nextPrograms.length > 0 && !params.program && !params.search && !params.levelCode) {
          this.discoveredPrograms.set(nextPrograms);
        }

        // Automatically cache, refresh & prune offline courses in the background for Pro+ users
        const userId = this.session.user()?.id;
        if (
          userId &&
          !this.isPublicPreview &&
          this.session.hasOfflineAccess() &&
          !params.search &&
          !params.levelCode &&
          !params.program &&
          params.page === 1
        ) {
          void this.offlineStorage.autoSyncCatalogCourses(userId, res.items);
        }

        return res;
      } catch (err) {
        const fallback = await loadOfflineFallback();
        if (fallback) return fallback;
        throw err;
      }
    },
  });

  protected readonly items = computed(() => {
    const all = this.coursesResource.value()?.items ?? [];
    if (this.offlineOnly() && !this.loadedFromOfflineCache()) {
      const downloaded = this.offlineStorage.downloadedCourseIds();
      return all.filter((c) => downloaded.has(c.id));
    }
    return all;
  });
  protected readonly totalModules = computed(() =>
    this.items().reduce((acc, c) => acc + c.moduleCount, 0),
  );
  protected readonly totalLessons = computed(() =>
    this.items().reduce((acc, c) => acc + c.lessonCount, 0),
  );
  protected readonly totalPages = computed(() => this.coursesResource.value()?.totalPages ?? 1);
  protected readonly hasActiveFilters = computed(
    () =>
      this.searchText().trim().length > 0 ||
      this.selectedLevel().length > 0 ||
      this.selectedProgram().length > 0 ||
      this.selectedLanguage().length > 0 ||
      this.offlineOnly(),
  );

  protected onSearchInput(event: Event): void {
    this.searchText.set((event.target as HTMLInputElement).value);
    this.page.set(1);
    this.syncQueryParams();
  }

  protected onLevelChange(level: string): void {
    this.selectedLevel.set(level);
    this.page.set(1);
    this.syncQueryParams();
  }

  protected onProgramChange(program: string): void {
    this.selectedProgram.set(program);
    this.page.set(1);
    this.syncQueryParams();
  }

  protected onLanguageChange(language: string): void {
    this.selectedLanguage.set(language);
    this.page.set(1);
    this.syncQueryParams();
  }

  protected clearFilters(): void {
    this.searchText.set('');
    this.selectedLevel.set('');
    this.selectedProgram.set('');
    this.selectedLanguage.set('');
    this.offlineOnly.set(false);
    this.page.set(1);
    this.syncQueryParams();
  }

  protected toggleOfflineOnly(): void {
    this.offlineOnly.update((v) => !v);
    this.page.set(1);
  }

  protected goToPage(nextPage: number): void {
    if (nextPage < 1 || nextPage > this.totalPages()) {
      return;
    }
    this.page.set(nextPage);
    this.syncQueryParams();
  }

  private syncQueryParams(): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        q: this.searchText().trim() || null,
        level: this.selectedLevel() || null,
        program: this.selectedProgram() || null,
        language: this.selectedLanguage() || null,
        page: this.page() > 1 ? this.page() : null,
      },
      replaceUrl: true,
    });
  }
}
