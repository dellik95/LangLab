import { Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { UiAlert, UiButton, UiField, UiInput, UiSelect, UiTextarea } from '../../../shared/ui';
import { AdminCmsApiService } from '../admin-cms-api.service';
import { AdminCourseDetailDto, AdminCoursesApiService } from './admin-courses-api.service';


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
  protected readonly programPresets = this.languageStore.programs;
  protected readonly saving = signal(false);
  protected readonly uploadingCover = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly formModel = linkedSignal<AdminCourseDetailDto | null, CourseFormModel>({
    source: this.editingCourse,
    computation: (course, previous) => {
      const draft = previous?.source === course ? previous.value : undefined;
      const values = draft ?? course;
      return {
        slug: values?.slug ?? '',
        targetLanguage: values?.targetLanguage || this.languageStore.defaultLanguage()?.code || '',
        instructionLocale: values?.instructionLocale || this.i18n.locale(),
        levelCode: values?.levelCode || this.languageStore.levels()[0] || '',
        program: values?.program ?? '',
        coverUrl: values?.coverUrl ?? '',
        title: values?.title ?? '',
        summary: values?.summary ?? '',
      };
    },
  });
  protected readonly languageSelectOptions = this.languageStore.languageOptions;
  protected readonly levelSelectOptions = this.languageStore.levelOptions;

  protected readonly instructionLocaleOptions = computed(() => this.languageStore.instructionLocales().map(value => ({
    value, label: new Intl.DisplayNames([this.i18n.locale()], { type: 'language' }).of(value) ?? value,
  })));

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
            levelScale: editing.levelScale || this.languageStore.data()?.levelScale || '',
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
            levelScale: this.languageStore.languages().find(l => l.code === value.targetLanguage)?.levelScale ?? this.languageStore.data()?.levelScale ?? '',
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
