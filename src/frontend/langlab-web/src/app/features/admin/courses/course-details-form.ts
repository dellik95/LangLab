import { courseFields, type CourseFormModel } from './course-draft';
import { imageAccept, mediaPayload, validMedia } from '../media/media-upload';
import { MediaApiService } from '../media/media-api.service';
import { Component, computed, DestroyRef, inject, input, linkedSignal, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { UiAlert, UiButton, UiField, UiInput, UiSelect, UiTextarea } from '../../../shared/ui';
import { AdminCourseDetailDto, AdminCoursesApiService } from './admin-courses-api.service';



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
  private readonly mediaApi = inject(MediaApiService);
  private readonly i18n = inject(I18nStore);
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly destroy = inject(DestroyRef);
  protected readonly imageAccept = imageAccept;
  protected readonly programPresets = this.languageStore.programs;
  protected readonly saving = signal(false);
  protected readonly uploadingCover = signal(false);
  protected readonly errorMessage = linkedSignal({
    source: () => this.editingCourse()?.id,
    computation: (): string | null => null,
  });
  private readonly submitted = linkedSignal({
    source: () => this.editingCourse()?.id,
    computation: () => false,
  });
  protected readonly formModel = linkedSignal<AdminCourseDetailDto | null, CourseFormModel & { baseVersion?: number }>({
    source: this.editingCourse,
    computation: (course, previous) => {
      const sameCourse = previous && previous.source?.id === course?.id;
      if (sameCourse && previous.value.baseVersion !== undefined) return previous.value;
      const values = previous?.source === course ? previous.value : course;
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

  protected requiredError(field: keyof CourseFormModel): string | null {
    if (!this.submitted() || (field === 'slug' && this.editingCourse())) return null;
    return this.formModel()[field].trim() ? null : this.i18n.translate('editor.requiredField');
  }

  protected updateField<K extends keyof CourseFormModel>(field: K, value: CourseFormModel[K]): void {
    this.formModel.update(prev => ({
      ...prev, [field]: value, baseVersion: prev.baseVersion ?? this.editingCourse()?.version,
    }));
  }

  protected async chooseCover(event: Event): Promise<void> {
    const picker = event.target as HTMLInputElement;
    const file = picker.files?.item(0);
    picker.value = '';
    if (!file || this.saving() || this.uploadingCover()) return;

    this.uploadingCover.set(true);
    this.errorMessage.set(null);
    const owner = this.editingCourse()?.id;
    const original = this.formModel().coverUrl;
    try {
      if (!validMedia(file, true)) {
        this.errorMessage.set(this.i18n.translate('editor.invalidMedia'));
        return;
      }
      const asset = await firstValueFrom(this.mediaApi.uploadMedia(mediaPayload(file)));
      if (this.destroy.destroyed || owner !== this.editingCourse()?.id || this.formModel().coverUrl !== original) return;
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

    this.submitted.set(true);
    const value = this.formModel();
    const editing = this.editingCourse();
    const scale = editing?.levelScale || this.languageStore.languages().find(lang => lang.code === value.targetLanguage)?.levelScale ||
      this.languageStore.data()?.levelScale || '';
    const fields = courseFields(value, scale);
    if (!fields || (!editing && !value.slug.trim())) {
      this.errorMessage.set(this.i18n.translate('editor.courseRequired'));
      return;
    }
    this.saving.set(true);
    this.errorMessage.set(null);
    try {
      if (editing) {
        await firstValueFrom(this.api.updateCourse(editing.id, {
          ...fields, expectedVersion: value.baseVersion ?? editing.version,
        }));
      } else {
        await firstValueFrom(this.api.createCourse({
          ...fields, slug: value.slug.trim().toLowerCase(), targetLanguage: value.targetLanguage,
        }));
      }
      if (!this.destroy.destroyed && this.formModel() === value) this.saved.emit();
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
