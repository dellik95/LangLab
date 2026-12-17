import { Component, computed, inject, resource, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LessonReader } from '../../../shared/ui/lesson-reader/lesson-reader';
import { parseHandbookJson } from '../../../shared/ui/lesson-handbook/handbook.models';
import { UiIcon, UiStateBox } from '../../../shared/ui';
import { UiLessonHandbook } from '../../../shared/ui/lesson-handbook/ui-lesson-handbook';
import { AdminCoursesApiService } from './admin-courses-api.service';

@Component({
  selector: 'll-admin-lesson-preview-page',
  imports: [LessonReader, RouterLink, TranslatePipe, UiIcon, UiLessonHandbook, UiStateBox],
  template: `
    <section class="space-y-6">
      @if (lesson(); as item) {
        <nav [attr.aria-label]="'controls.breadcrumb' | t" class="flex items-center justify-between gap-3 text-sm text-[var(--color-text-secondary)]">
          <a
            [routerLink]="['/admin/courses', item.courseId]"
            class="inline-flex items-center gap-1.5 text-[var(--color-primary)] hover:underline font-medium"
          >
            <ll-icon name="chevron-left" [size]="15" />
            {{ item.courseTitle }}
          </a>
        </nav>

        @if (handbookDoc(); as doc) {
          <ll-lesson-handbook
            [handbook]="doc"
            [title]="item.title"
            [summary]="item.summary"
            [moduleTitle]="item.moduleTitle"
            [targetLanguage]="item.targetLanguage"
            [lessonId]="item.id"
          />
        } @else {
          <ll-lesson-reader
            [title]="item.title"
            [summary]="item.summary"
            [moduleTitle]="item.moduleTitle"
            [targetLanguage]="item.targetLanguage"
            [theoryText]="item.theoryText"
            [examplesText]="item.examplesText"
            [previewMode]="true"
          />
        }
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
  protected readonly handbookDoc = computed(() => parseHandbookJson(this.lesson()?.contentJson ?? null));
}
