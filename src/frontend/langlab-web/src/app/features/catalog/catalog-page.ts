import { Component, computed, inject, resource, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import {
  CourseCardData,
  PillOption,
  TargetLanguageSelector,
  UiButton,
  UiCourseCard,
  UiPillFilter,
  UiStateBox,
} from '../../shared/ui';
import { CatalogApiService } from './catalog-api.service';

const CATALOG_PAGE_SIZE = 12;
const CEFR_LEVELS = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'] as const;

@Component({
  selector: 'll-catalog-page',
  imports: [
    TargetLanguageSelector,
    TranslatePipe,
    UiButton,
    UiCourseCard,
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

  private readonly initialParams = this.route.snapshot.queryParamMap;
  protected readonly isPublicPreview = Boolean(this.route.snapshot.data['publicPreview']);

  protected readonly searchText = signal(this.initialParams.get('q') ?? '');
  protected readonly selectedLevel = signal(this.initialParams.get('level') ?? '');
  protected readonly selectedLanguage = signal(this.initialParams.get('language') ?? '');
  protected readonly page = signal(Math.max(1, Number(this.initialParams.get('page')) || 1));
  protected readonly viewMode = signal<'grid' | 'list'>('grid');

  protected readonly guestPreviewMode = computed(
    () => this.isPublicPreview && !this.session.isAuthenticated(),
  );

  protected courseLink(course: CourseCardData): string | readonly unknown[] {
    if (this.guestPreviewMode()) {
      return '/auth/register';
    }
    return ['/app/courses', course.slug];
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
