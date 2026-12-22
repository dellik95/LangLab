import { GenerateLessonBlocksResponseDto, CourseStudioApiService } from './course-studio-api.service';
import { Component, computed, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { parseHandbookJson } from '../../../shared/ui/lesson-handbook/handbook.models';
import { UiAlert, UiButton, UiField, UiIcon, UiInput, UiTextarea } from '../../../shared/ui';
import { UiLessonHandbook } from '../../../shared/ui/lesson-handbook/ui-lesson-handbook';
import { AdminCourseDetailDto, AdminCoursesApiService, AdminModuleDetailDto } from './admin-courses-api.service';

@Component({
  selector: 'll-module-lesson-generator',
  imports: [TranslatePipe, UiAlert, UiButton, UiField, UiIcon, UiInput, UiLessonHandbook, UiTextarea],
  template: `
    <section class="space-y-4">
      <div class="flex items-center justify-between gap-2">
        <h2 id="ai-module-gen-modal-title" class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
          <ll-icon name="sparkles" [size]="18" class="text-[var(--color-primary)]" />
          {{ 'studio.generateModuleLesson' | t }} · {{ module().title }}
        </h2>
        <ll-button variant="ghost" size="sm" [disabled]="busy()" (clicked)="closed.emit()">
          <ll-icon name="x" [size]="15" />
          {{ 'common.close' | t }}
        </ll-button>
      </div>
      @if (error(); as message) { <ll-alert tone="error" [message]="message" /> }
      @if (draft(); as lesson) {
        @if (handbook(); as doc) {
          @defer (on immediate) {
            <ll-lesson-handbook [handbook]="doc" [title]="lesson.title" [summary]="lesson.summary"
              [targetLanguage]="course().targetLanguage" [moduleTitle]="module().title" [lessonId]="slug" />
          } @placeholder {
            <div class="min-h-24" aria-busy="true"></div>
          } @error {
            <p role="alert">{{ 'common.errorGeneric' | t }}</p>
          }
        }
      } @else {
        <ll-field fieldId="ai-lesson-topic" [label]="'studio.lessonTopic' | t" [required]="true">
          <ll-input inputId="ai-lesson-topic" [(value)]="topic" [disabled]="busy()" />
        </ll-field>
        <ll-field fieldId="ai-lesson-notes" [label]="'studio.optionalNotes' | t">
          <ll-textarea inputId="ai-lesson-notes" [(value)]="notes" [rows]="3" [disabled]="busy()" />
        </ll-field>
      }
      <div class="flex flex-wrap gap-2">
        @if (draft()) {
          <ll-button variant="primary" [loading]="busy()" (clicked)="save()">{{ 'studio.addDraftLesson' | t }}</ll-button>
          <ll-button [disabled]="busy()" (clicked)="draft.set(null)">{{ 'common.back' | t }}</ll-button>
        } @else {
          <ll-button variant="primary" [loading]="busy()" [disabled]="!topic().trim()" (clicked)="generate()">
            {{ 'studio.generateModuleLesson' | t }}
          </ll-button>
        }
        <ll-button variant="secondary" [disabled]="busy()" (clicked)="closed.emit()">{{ 'common.cancel' | t }}</ll-button>
      </div>
    </section>
  `,
})
export class ModuleLessonGenerator {
  readonly course = input.required<AdminCourseDetailDto>();
  readonly module = input.required<AdminModuleDetailDto>();
  readonly closed = output<void>();
  readonly saved = output<void>();
  private readonly courseStudioApi = inject(CourseStudioApiService);
  private readonly courses = inject(AdminCoursesApiService);
  private readonly i18n = inject(I18nStore);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly slug = 'lesson-' + crypto.randomUUID();
  protected readonly topic = signal('');
  protected readonly notes = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly draft = signal<GenerateLessonBlocksResponseDto | null>(null);
  protected readonly handbook = computed(() => parseHandbookJson(this.draft()?.contentJson ?? null));

  protected async generate(): Promise<void> {
    if (this.busy() || !this.topic().trim()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      const course = this.course();
      const module = this.module();
      const lesson = await firstValueFrom(this.courseStudioApi.generateLessonBlocks({
        topicOrTitle: this.topic().trim(), moduleTitle: module.title, lessonFocus: this.notes(),
        sourceText: [course.title, course.summary, module.title, module.summary, this.topic(), this.notes()].filter(Boolean).join('\n'),
        targetLanguage: course.targetLanguage, instructionLocale: course.instructionLocale, levelCode: course.levelCode,
        targetAudience: 'adults', pedagogicalStyle: 'practical', existingHandbookJson: null,
      }).pipe(takeUntilDestroyed(this.destroyRef)));
      this.draft.set(lesson);
    } catch (error) {
      this.error.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally { this.busy.set(false); }
  }

  protected async save(): Promise<void> {
    const lesson = this.draft();
    if (!lesson || this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      await firstValueFrom(this.courses.createLesson(this.module().id, {
        slug: this.slug, title: lesson.title, summary: lesson.summary, theoryText: lesson.theoryText,
        examplesText: lesson.examplesText, contentJson: lesson.contentJson,
      }));
      this.saved.emit();
    } catch (error) {
      this.error.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally { this.busy.set(false); }
  }
}
