import { Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { DEFAULT_LOCALES } from '../../../core/constants/app.constants';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { UiAlert, UiButton, UiField, UiInput, UiSelect, UiSelectOption, UiTextarea } from '../../../shared/ui';
import { AdminCmsApiService } from '../admin-cms-api.service';
import { AdminCourseDetailDto, AdminCoursesApiService } from './admin-courses-api.service';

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
  coverUrl: string;
  title: string;
  summary: string;
}

@Component({
  selector: 'll-course-details-form',
  imports: [TranslatePipe, UiAlert, UiButton, UiField, UiInput, UiSelect, UiTextarea],
  templateUrl: './course-details-form.html',
})
export class CourseDetailsForm {
  readonly editingCourse = input<AdminCourseDetailDto | null>(null);
  readonly saved = output<void>();
  readonly cancelled = output<void>();
  private readonly api = inject(AdminCoursesApiService);
  private readonly mediaApi = inject(AdminCmsApiService);
  private readonly i18n = inject(I18nStore);
  private readonly languageStore = inject(LanguageRegistryStore);
  protected readonly programPresets = PROGRAM_PRESETS;
  protected readonly saving = signal(false);
  protected readonly uploadingCover = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly formModel = linkedSignal<CourseFormModel>(() => {
    const course = this.editingCourse();
    return { slug: course?.slug ?? '', targetLanguage: course?.targetLanguage ?? DEFAULT_LOCALES.defaultTarget,
      instructionLocale: course?.instructionLocale ?? this.i18n.locale(), levelCode: course?.levelCode ?? 'A1',
      program: course?.program ?? '', coverUrl: course?.coverUrl ?? '', title: course?.title ?? '', summary: course?.summary ?? '' };
  });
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

  protected readonly instructionLocaleOptions: readonly UiSelectOption[] = [
    { value: 'uk', label: 'Українська (uk)' },
    { value: 'en', label: 'English (en)' },
  ];

  protected updateField<K extends keyof CourseFormModel>(field: K, value: CourseFormModel[K]): void {
    this.formModel.update((prev) => ({ ...prev, [field]: value }));
  }

  protected async chooseCover(event: Event): Promise<void> {
    const picker = event.target as HTMLInputElement;
    const file = picker.files?.item(0);
    picker.value = '';
    if (!file || this.saving() || this.uploadingCover()) return;

    this.uploadingCover.set(true);
    this.errorMessage.set(null);
    const data = new FormData();
    data.append('file', file);
    try {
      const asset = await firstValueFrom(this.mediaApi.uploadMedia(data));
      if (asset.kind.toLowerCase() !== 'image') {
        this.errorMessage.set(this.i18n.translate('admin.courseCoverImageRequired'));
        return;
      }
      this.updateField('coverUrl', asset.publicUrl);
    } catch (error: unknown) {
      this.errorMessage.set(
        (isApiError(error) && error.detail) || this.i18n.translate('common.errorGeneric'),
      );
    } finally {
      this.uploadingCover.set(false);
    }
  }

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving() || this.uploadingCover()) {
      return;
    }

    const value = this.formModel();
    if (!value.title.trim() || (!this.editingCourse() && !value.slug.trim())) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);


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
            coverUrl: value.coverUrl.trim() || null,
            expectedVersion: editing.version,
          }),
        );
      } else {
        await firstValueFrom(
          this.api.createCourse({
            slug: value.slug.trim().toLowerCase(),
            coverUrl: value.coverUrl.trim() || null,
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

      this.saved.emit();
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
