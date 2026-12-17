import { Component, inject, signal, DestroyRef, linkedSignal, input, output } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiTextarea,
} from '../../../shared/ui';
import { AdminCoursesApiService, AdminModuleDetailDto } from './admin-courses-api.service';

interface LessonFormModel {
  slug: string;
  title: string;
  summary: string;
  theoryText: string;
  examplesText: string;
  position: number;
}

@Component({
  selector: 'll-course-lesson-form',
  imports: [UiAlert, UiCard, UiButton, UiIcon, UiField, UiInput, UiTextarea, TranslatePipe],
  templateUrl: './course-lesson-form.html',
})
export class CourseLessonForm {
  private readonly api = inject(AdminCoursesApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  private readonly destroy = inject(DestroyRef);
  readonly cancelled = output<void>();
  readonly saved = output<void>();
  readonly parent = input.required<AdminModuleDetailDto>();
  protected readonly lessonModel = linkedSignal<LessonFormModel>(() => ({
    title: '',
    slug: '',
    summary: '',
    theoryText: '',
    examplesText: '',
    position: this.parent().lessons.length + 1,
  }));

  protected updateLessonField<K extends keyof LessonFormModel>(
    field: K,
    value: LessonFormModel[K],
  ): void {
    this.lessonModel.update((prev) => ({ ...prev, [field]: value }));
  }

  protected async saveLesson(event: Event): Promise<void> {
    event.preventDefault();
    const moduleId = this.parent().id;
    if (!moduleId || this.saving()) {
      return;
    }

    const value = this.lessonModel();
    if (!value.title.trim() || !value.slug.trim()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    this.traceId.set(null);

    try {
      await firstValueFrom(
        this.api.createLesson(moduleId, {
          slug: value.slug.trim().toLowerCase(),
          title: value.title.trim(),
          summary: value.summary.trim(),
          theoryText: value.theoryText,
          examplesText: value.examplesText,
          position: Number(value.position) || null,
        }),
      );

      if (!this.destroy.destroyed && value === this.lessonModel()) this.saved.emit();
    } catch (error: unknown) {
      this.handleError(error);
    } finally {
      this.saving.set(false);
    }
  }

  private handleError(error: unknown): void {
    if (isApiError(error)) {
      this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
      this.traceId.set(error.traceId);
    } else {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    }
  }
}
