import { Component, computed, inject, resource, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LessonReader, UiStateBox } from '../../../shared/ui';
import { AdminCoursesApiService } from './admin-courses-api.service';

@Component({
  selector: 'll-admin-lesson-preview-page',
  imports: [LessonReader, RouterLink, TranslatePipe, UiStateBox],
  template: `
    <section class="space-y-6 max-w-4xl">
      @if (lesson(); as item) {
        <nav aria-label="Breadcrumb" class="text-sm text-[var(--color-text-secondary)]">
          <a
            [routerLink]="['/admin/courses', item.courseId]"
            class="text-[var(--color-primary)] hover:underline"
          >
            ← {{ item.courseTitle }}
          </a>
        </nav>

        <ll-lesson-reader
          [title]="item.title"
          [summary]="item.summary"
          [moduleTitle]="item.moduleTitle"
          [targetLanguage]="item.targetLanguage"
          [theoryText]="item.theoryText"
          [examplesText]="item.examplesText"
          [previewMode]="true"
        />
      } @else if (lessonResource.isLoading()) {
        <ll-state-box kind="loading" [title]="'common.loading' | t" />
      } @else {
        <ll-state-box kind="error" [title]="'common.errorGeneric' | t" />
      }
    </section>
  `,
})
export class AdminLessonPreviewPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(AdminCoursesApiService);

  private readonly lessonId = signal(this.route.snapshot.paramMap.get('id') ?? '');

  protected readonly lessonResource = resource({
    params: () => this.lessonId(),
    loader: ({ params }) => firstValueFrom(this.api.previewLesson(params)),
  });

  protected readonly lesson = computed(() => this.lessonResource.value() ?? null);
}
