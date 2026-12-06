import { NgOptimizedImage } from '@angular/common';
import { Component, computed, effect, inject, resource, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { CourseProgressItemDto } from '../../core/progress/progress.models';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import {
  BadgeTone,
  CourseCardData,
  PillOption,
  TargetLanguageSelector,
  UiBadge,
  UiButton,
  UiCourseCard,
  UiIcon,
  UiPillFilter,
  UiStateBox,
} from '../../shared/ui';
import { CatalogApiService } from './catalog-api.service';

const CATALOG_PAGE_SIZE = 12;
const CEFR_LEVELS = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'] as const;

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
    coverUrl: '/images/hero-spain.jpg',
  },
];

@Component({
  selector: 'll-catalog-page',
  imports: [
    NgOptimizedImage,
    TargetLanguageSelector,
    TranslatePipe,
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
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18nStore);
  protected readonly session = inject(SessionStore);
  private readonly progressStore = inject(StudentProgressStore);

  private readonly queryParamMap = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  protected readonly isPublicPreview = Boolean(this.route.snapshot.data['publicPreview']);

  protected readonly searchText = signal(this.route.snapshot.queryParamMap.get('q') ?? '');
  protected readonly selectedLevel = signal(this.route.snapshot.queryParamMap.get('level') ?? '');
  protected readonly selectedLanguage = signal(this.route.snapshot.queryParamMap.get('language') ?? '');
  protected readonly page = signal(Math.max(1, Number(this.route.snapshot.queryParamMap.get('page')) || 1));
  protected readonly viewMode = signal<'grid' | 'list'>('grid');
  protected readonly upcomingCourses = UPCOMING_COURSES;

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
    if (this.guestPreviewMode()) {
      return '/auth/register';
    }
    return ['/app/courses', course.slug];
  }

  protected courseCtaLink(course: CourseCardData): string | readonly unknown[] {
    if (this.guestPreviewMode()) {
      return '/auth/register';
    }
    const active = this.activeCourseProgressBySlug().get(course.slug);
    if (active && active.nextLessonId && (active.progressPercent > 0 || active.lastActivityAtUtc)) {
      return ['/app/lessons', active.nextLessonId];
    }
    return ['/app/courses', course.slug];
  }

  protected courseCtaLabel(course: CourseCardData): string | null {
    if (this.guestPreviewMode()) {
      return null;
    }
    const active = this.activeCourseProgressBySlug().get(course.slug);
    if (active && active.nextLessonId && (active.progressPercent > 0 || active.lastActivityAtUtc)) {
      return this.i18n.translate('catalog.continueCourse');
    }
    return null;
  }

  protected readonly levelOptions = computed<readonly PillOption[]>(() => [
    { value: '', label: this.i18n.translate('catalog.allLevels') },
    ...CEFR_LEVELS.map((level) => ({ value: level, label: level })),
  ]);

  protected readonly coursesResource = resource({
    params: () => ({
      search: this.searchText().trim() || null,
      targetLanguage: this.selectedLanguage().trim() || null,
      instructionLocale: null,
      levelCode: this.selectedLevel().trim() || null,
      page: this.page(),
      pageSize: CATALOG_PAGE_SIZE,
    }),
    loader: ({ params }) => firstValueFrom(this.api.queryCourses(params)),
  });

  protected readonly items = computed(() => this.coursesResource.value()?.items ?? []);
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
      this.selectedLanguage().length > 0,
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

  protected onLanguageChange(language: string): void {
    this.selectedLanguage.set(language);
    this.page.set(1);
    this.syncQueryParams();
  }

  protected clearFilters(): void {
    this.searchText.set('');
    this.selectedLevel.set('');
    this.selectedLanguage.set('');
    this.page.set(1);
    this.syncQueryParams();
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
        language: this.selectedLanguage() || null,
        page: this.page() > 1 ? this.page() : null,
      },
      replaceUrl: true,
    });
  }
}
