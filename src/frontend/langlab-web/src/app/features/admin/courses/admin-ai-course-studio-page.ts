import {
  CourseStudioApiService,
  GenerateCourseBlueprintRequestDto,
} from './course-studio-api.service';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiPageHeader,
} from '../../../shared/ui';
import { StudioGeneration } from './studio-generation';
import { StudioSource } from './studio-source';
import { StudioPreview } from './studio-preview';

@Component({
  selector: 'll-admin-ai-course-studio-page',
  imports: [
    UiPageHeader,
    UiIcon,
    UiAlert,
    UiButton,
    StudioSource,
    UiCard,
    UiBadge,
    UiField,
    UiInput,
    StudioPreview,
    TranslatePipe,
    RouterLink,
  ],
  providers: [StudioGeneration],
  templateUrl: './admin-ai-course-studio-page.html',
})
export class AdminAiCourseStudioPage {
  private readonly courseStudioApi = inject(CourseStudioApiService);
  private readonly i18n = inject(I18nStore);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly lessonCount = computed(
    () => this.blueprint()?.modules.reduce((n, m) => n + m.lessons.length, 0) ?? 0,
  );
  protected readonly readyCount = computed(
    () =>
      this.blueprint()?.modules.reduce(
        (n, m) => n + m.lessons.filter((l) => l.contentJson).length,
        0,
      ) ?? 0,
  );
  protected readonly committing = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  protected readonly generation = inject(StudioGeneration);
  protected readonly generating = this.generation.busy;
  protected readonly blueprint = this.generation.blueprint;
  protected readonly committed = signal<string | null>(null);

  protected async generate(
    source?: GenerateCourseBlueprintRequestDto,
    only?: { module: number; lesson: number },
  ) {
    if (this.committed() || this.committing() || this.generating()) return;
    this.feedback.set(null);
    try {
      await this.generation.run(source, only);
      if (this.generation.cancelled()) {
        this.feedbackTone.set('info');
        this.feedback.set(this.i18n.translate('ai.requestCancelled'));
      }
    } catch (error) {
      if (!this.destroyRef.destroyed) this.showError(error);
    }
  }

  protected updateBlueprintMeta(field: 'title' | 'slug' | 'summary', value: string): void {
    this.blueprint.update((bp) => (bp ? { ...bp, [field]: value } : null));
  }

  protected async commitBlueprint(): Promise<void> {
    const bp = this.blueprint();
    if (
      !bp ||
      this.committed() ||
      this.committing() ||
      this.generating() ||
      !this.lessonCount() ||
      this.lessonCount() !== this.readyCount()
    )
      return;
    this.committing.set(true);
    this.feedback.set(null);
    try {
      const committed = await firstValueFrom(
        this.courseStudioApi.commitCourseBlueprint({
          title: bp.title,
          slug: bp.slug,
          summary: bp.summary,
          targetLanguage: bp.targetLanguage,
          instructionLocale: bp.instructionLocale,
          levelCode: bp.levelCode,
          targetAudience: bp.targetAudience,
          pedagogicalStyle: bp.pedagogicalStyle,
          modules: bp.modules,
        }),
      );
      if (this.destroyRef.destroyed) return;
      this.committed.set(committed.courseId);
      await this.router.navigate(['/admin/courses', committed.courseId]);
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.committing.set(false);
    }
  }

  private showError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedback.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
  }
}
