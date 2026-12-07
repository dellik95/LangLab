import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { DEFAULT_LOCALES } from '../../../core/constants/app.constants';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { ThemeImagePipe } from '../../../core/theme/theme-image.pipe';
import {
  BadgeTone,
  PillOption,
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiDataTable,
  UiField,
  UiIcon,
  UiInput,
  UiPageHeader,
  UiPillFilter,
  UiSelect,
  UiSelectOption,
  UiStatCard,
  UiTextarea,
} from '../../../shared/ui';
import {
  AdminCoursesApiService,
  AdminCourseSummaryDto,
  PublicationStatusValue,
} from './admin-courses-api.service';

const DEFAULT_PAGE_SIZE = 20;
const DEFAULT_LEVEL_SCALE = 'CEFR';
const COURSE_LEVELS = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'] as const;

const PROGRAM_PRESETS = [
  'Повна базова програма',
  'Життя та подорожі',
  'Кар’єра та вільне спілкування',
  'Розмовний інтенсив',
  'Іспанська для бізнесу',
  'Експрес-курс',
] as const;

interface CourseFormModel {
  slug: string;
  targetLanguage: string;
  instructionLocale: string;
  levelCode: string;
  program: string;
  title: string;
  summary: string;
}

@Component({
  selector: 'll-admin-courses-page',
  imports: [
    NgOptimizedImage,
    RouterLink,
    ThemeImagePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiDataTable,
    UiField,
    UiIcon,
    UiInput,
    UiPageHeader,
    UiPillFilter,
    UiSelect,
    UiStatCard,
    UiTextarea,
  ],
  templateUrl: './admin-courses-page.html',
})
export class AdminCoursesPage {
  private readonly api = inject(AdminCoursesApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly languageStore = inject(LanguageRegistryStore);

  protected readonly courseLevels = COURSE_LEVELS;
  protected readonly programPresets = PROGRAM_PRESETS;
  protected readonly searchText = signal('');
  protected readonly levelFilter = signal('');
  protected readonly statusFilter = signal('');
  protected readonly page = signal(1);
  protected readonly showCreateForm = signal(false);
  protected readonly editingCourse = signal<AdminCourseSummaryDto | null>(null);
  protected readonly pendingStatusChange = signal<{
    course: AdminCourseSummaryDto;
    targetStatus: PublicationStatusValue;
  } | null>(null);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);

  protected readonly formModel = signal<CourseFormModel>({
    slug: '',
    targetLanguage: DEFAULT_LOCALES.defaultTarget,
    instructionLocale: DEFAULT_LOCALES.uk,
    levelCode: 'A1',
    program: '',
    title: '',
    summary: '',
  });

  protected readonly statusOptions = computed<readonly PillOption[]>(() => [
    { value: '', label: this.i18n.translate('common.all') },
    { value: 'Draft', label: this.i18n.translate('admin.statusDraft') },
    { value: 'Published', label: this.i18n.translate('admin.statusPublished') },
    { value: 'Archived', label: this.i18n.translate('admin.statusArchived') },
  ]);

  protected readonly languageSelectOptions = computed<readonly UiSelectOption[]>(() => {
    const langs = this.languageStore.languages();
    if (langs.length === 0) {
      return [{ value: 'es', label: 'Español (es)' }];
    }
    return langs.map((l) => ({ value: l.code, label: `${l.nativeName} (${l.code})` }));
  });

  protected readonly levelSelectOptions: readonly UiSelectOption[] = COURSE_LEVELS.map((level) => ({
    value: level,
    label: level,
  }));

  protected readonly levelFilterOptions = computed<readonly PillOption[]>(() => [
    { value: '', label: this.i18n.translate('catalog.allLevels') },
    ...COURSE_LEVELS.map((level) => ({ value: level, label: level })),
  ]);

  protected readonly instructionLocaleOptions: readonly UiSelectOption[] = [
    { value: 'uk', label: 'Українська (uk)' },
    { value: 'en', label: 'English (en)' },
  ];

  protected readonly coursesResource = resource({
    params: () => ({
      search: this.searchText().trim() || null,
      targetLanguage: null,
      levelCode: this.levelFilter() || null,
      status: (this.statusFilter() || null) as PublicationStatusValue | null,
      page: this.page(),
      pageSize: DEFAULT_PAGE_SIZE,
    }),
    loader: ({ params }) => firstValueFrom(this.api.queryCourses(params)),
  });

  protected readonly items = computed(() => this.coursesResource.value()?.items ?? []);
  protected readonly totalPages = computed(() => this.coursesResource.value()?.totalPages ?? 1);
  protected readonly totalCoursesCount = computed(() => this.coursesResource.value()?.totalCount ?? 0);
  protected readonly publishedCount = computed(() => this.items().filter((c) => c.status === 'Published').length);
  protected readonly draftCount = computed(() => this.items().filter((c) => c.status === 'Draft').length);
  protected readonly archivedCount = computed(() => this.items().filter((c) => c.status === 'Archived').length);

  protected onSearchChange(next: string): void {
    this.searchText.set(next);
    this.page.set(1);
  }

  protected updateField<K extends keyof CourseFormModel>(field: K, value: CourseFormModel[K]): void {
    this.formModel.update((prev) => ({ ...prev, [field]: value }));
  }

  protected onStatusChange(next: string): void {
    this.statusFilter.set(next);
    this.page.set(1);
  }

  protected onLevelFilterChange(next: string): void {
    this.levelFilter.set(next);
    this.page.set(1);
  }

  protected onPageChange(nextPage: number): void {
    this.page.set(nextPage);
  }

  protected openCreateForm(): void {
    this.editingCourse.set(null);
    this.errorMessage.set(null);
    this.traceId.set(null);
    this.formModel.set({
      slug: '',
      targetLanguage: DEFAULT_LOCALES.defaultTarget,
      instructionLocale: this.i18n.locale(),
      levelCode: 'A1',
      program: '',
      title: '',
      summary: '',
    });
    this.showCreateForm.set(true);
  }

  protected openEditForm(course: AdminCourseSummaryDto): void {
    this.editingCourse.set(course);
    this.errorMessage.set(null);
    this.traceId.set(null);
    this.formModel.set({
      slug: course.slug,
      targetLanguage: course.targetLanguage,
      instructionLocale: course.instructionLocale,
      levelCode: course.levelCode,
      program: course.program ?? '',
      title: course.title,
      summary: course.summary,
    });
    this.showCreateForm.set(true);
  }

  protected closeForm(): void {
    this.showCreateForm.set(false);
    this.editingCourse.set(null);
  }

  protected statusTone(status: PublicationStatusValue): BadgeTone {
    switch (status) {
      case 'Published':
        return 'success';
      case 'Archived':
        return 'neutral';
      default:
        return 'warning';
    }
  }

  protected statusLabelKey(status: PublicationStatusValue): string {
    switch (status) {
      case 'Published':
        return 'admin.statusPublished';
      case 'Archived':
        return 'admin.statusArchived';
      default:
        return 'admin.statusDraft';
    }
  }

  protected promptStatusChange(
    course: AdminCourseSummaryDto,
    targetStatus: PublicationStatusValue,
  ): void {
    this.pendingStatusChange.set({ course, targetStatus });
  }

  protected async confirmStatusChange(): Promise<void> {
    const pending = this.pendingStatusChange();
    if (!pending || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    this.traceId.set(null);

    try {
      await firstValueFrom(
        this.api.changeStatus(pending.course.id, {
          targetStatus: pending.targetStatus,
          expectedVersion: pending.course.version,
        }),
      );
      this.pendingStatusChange.set(null);
      this.coursesResource.reload();
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
      this.pendingStatusChange.set(null);
    } finally {
      this.saving.set(false);
    }
  }

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    const value = this.formModel();
    if (!value.title.trim() || (!this.editingCourse() && !value.slug.trim())) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    this.traceId.set(null);

    try {
      const editing = this.editingCourse();
      if (editing) {
        await firstValueFrom(
          this.api.updateCourse(editing.id, {
            title: value.title.trim(),
            summary: value.summary.trim(),
            levelScale: editing.levelScale || DEFAULT_LEVEL_SCALE,
            levelCode: value.levelCode,
            program: value.program.trim() || null,
            instructionLocale: value.instructionLocale,
            coverUrl: editing.coverUrl,
            expectedVersion: editing.version,
          }),
        );
      } else {
        await firstValueFrom(
          this.api.createCourse({
            slug: value.slug.trim().toLowerCase(),
            targetLanguage: value.targetLanguage,
            instructionLocale: value.instructionLocale,
            levelScale: DEFAULT_LEVEL_SCALE,
            levelCode: value.levelCode,
            program: value.program.trim() || null,
            title: value.title.trim(),
            summary: value.summary.trim(),
          }),
        );
      }

      this.closeForm();
      this.coursesResource.reload();
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
