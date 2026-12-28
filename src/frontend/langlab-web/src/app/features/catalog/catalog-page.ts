import { PublishedCoursesApiService } from '../../core/content/published-courses-api.service';
import { LanguageRegistryStore } from '../../core/languages/language-registry.store';
import { NgOptimizedImage } from '@angular/common';
import { Component, computed, DestroyRef, effect, inject, linkedSignal, resource, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { CatalogFilters, decodeCatalogQuery, loadCatalog } from './catalog-query';
import { I18nStore } from '../../core/i18n/i18n.store';
import { PluralPipe } from '../../core/i18n/plural.pipe';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { getGoalLabelKey } from '../../core/learning/goal-matching';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { injectCatalogGoals } from './catalog-goals';
import { CourseProgressItemDto } from '../../core/progress/progress.models';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import { CourseCardData, UiCourseCard } from '../../shared/ui/course-card/ui-course-card';
import { PillOption, UiAlert, UiBadge, UiButton, UiIcon, UiPillFilter, UiStateBox } from '../../shared/ui';
import { TargetLanguageSelector } from '../../shared/ui/shell';

const SEARCH_DEBOUNCE_MS = 300;

@Component({
  selector: 'll-catalog-page',
  imports: [
    NgOptimizedImage,
    PluralPipe,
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
  protected readonly languageStore = inject(LanguageRegistryStore);
  private readonly api = inject(PublishedCoursesApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18nStore);
  protected readonly session = inject(SessionStore);
  private readonly progressStore = inject(StudentProgressStore);
  protected readonly offlineStorage = inject(OfflineStorageService);
  protected readonly goalLabelKey = getGoalLabelKey;

  private readonly queryParamMap = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  protected readonly isPublicPreview = Boolean(this.route.snapshot.data['publicPreview']);
  protected readonly userGoals = injectCatalogGoals(this.isPublicPreview);

  private readonly filters = computed(() => decodeCatalogQuery(this.queryParamMap(), this.languageStore.levels()), {
    equal: (a, b) => a.q === b.q && a.level === b.level && a.program === b.program &&
      a.language === b.language && a.page === b.page,
  });
  private searchTimer?: ReturnType<typeof setTimeout>;
  protected readonly searchText = linkedSignal(() => this.filters().q);
  protected readonly selectedLevel = computed(() => this.filters().level);
  protected readonly selectedProgram = computed(() => this.filters().program);
  protected readonly selectedLanguage = computed(() => this.filters().language);
  protected readonly page = computed(() => this.result()?.cached ? 1 : this.filters().page);
  protected readonly viewMode = signal<'grid' | 'list'>('grid');
  protected readonly offlineOnly = signal(false);

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.searchTimer));
    effect(() => {
      const result = this.result();
      if (!result || result.cached || result.filters !== this.filters()) return;
      const { level, program, q, page } = result.filters;
      if (level || program || q) return;
      const owner = result.offlineOwner;
      if (owner && page === 1) {
        untracked(() => void this.offlineStorage.autoSyncCatalogCourses(owner, result.data.items));
      }
    });
    effect(() => {
      if (!this.isPublicPreview && this.session.hasOfflineAccess() && this.offlineStorage.isOnline()) {
        // Make the detail route available on the first offline visit.
        void import('./course-detail-page').catch(() => undefined);
      }
    });
    effect(() => {
      const context = this.session.learningContext();
      if (context && !this.isPublicPreview) {
        untracked(() => void this.progressStore.ensureDashboard(context.language));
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
    ...this.languageStore.levelOptions(),
  ]);

  protected readonly programOptions = computed<readonly PillOption[]>(() => {
    const selected = this.selectedProgram();
    const available = this.languageStore.programs();
    const programs = selected && !available.includes(selected) ? [...available, selected] : available;
    if (programs.length === 0) {
      return [];
    }
    return [
      { value: '', label: this.i18n.translate('catalog.allPrograms') },
      ...programs.map((program) => ({ value: program, label: program })),
    ];
  });

  protected readonly coursesResource = resource({
    params: () => this.languageStore.loading() && !this.languageStore.data() ? undefined : ({
      filters: this.filters(),
      locale: this.i18n.locale(),
      isOnline: this.offlineStorage.isOnline(),
      owner: this.isPublicPreview ? null : this.session.learningContext(),
      offlineOwner: !this.isPublicPreview && this.session.hasOfflineAccess() ? this.session.learningContext()?.userId : undefined,
    }),
    loader: ({ params, abortSignal }) => loadCatalog(this.api, this.offlineStorage, params, abortSignal),
  });

  private readonly result = computed(() => this.coursesResource.hasValue() ? this.coursesResource.value() : null);
  protected readonly loadedFromOfflineCache = computed(() => this.result()?.cached ?? false);
  protected readonly items = computed(() => {
    const all = this.result()?.data.items ?? [];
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
  protected readonly totalPages = computed(() => this.result()?.data.totalPages ?? 1);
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
    clearTimeout(this.searchTimer);
    const origin = this.queryParamMap();
    this.searchTimer = setTimeout(() => {
      if (this.queryParamMap() === origin && this.searchText().trim() !== this.filters().q) {
        this.navigate({}, true);
      }
    }, SEARCH_DEBOUNCE_MS);
  }

  protected onLevelChange(level: string): void { this.navigate({ level }); }
  protected onProgramChange(program: string): void { this.navigate({ program }); }
  protected onLanguageChange(language: string): void { this.navigate({ language }); }

  protected clearFilters(): void {
    this.searchText.set('');
    this.offlineOnly.set(false);
    this.navigate({ level: '', program: '', language: '' });
  }

  protected toggleOfflineOnly(): void {
    this.offlineOnly.update(value => !value);
  }

  protected goToPage(page: number): void {
    if (page >= 1 && page <= this.totalPages()) this.navigate({ page });
  }

  // Search edits replace the current entry. Filters and page changes are back-button destinations.
  private navigate(changes: Partial<CatalogFilters>, replaceUrl = false): void {
    clearTimeout(this.searchTimer);
    const q = this.searchText().trim();
    const next = { ...this.filters(), page: 1, ...changes };
    void this.router.navigate([], {
      relativeTo: this.route, replaceUrl, queryParamsHandling: 'merge',
      queryParams: {
        q: q || null, level: next.level || null, program: next.program || null,
        language: next.language || null, page: next.page > 1 && q === this.filters().q ? next.page : null,
      },
    });
  }
}
