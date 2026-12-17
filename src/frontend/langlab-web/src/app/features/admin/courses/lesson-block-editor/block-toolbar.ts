import { LessonCmsDetailDto } from '../lesson-editing-api.service';
import { LessonRevisionsApiService } from '../lesson-revisions-api.service';
import { DatePipe } from '@angular/common';
import { Component, inject, input, output, signal, model } from '@angular/core';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon } from '../../../../shared/ui';
import { rxResource } from '@angular/core/rxjs-interop';
import { BlockEditorStore } from './block-editor.store';

export type StudioViewMode = 'split' | 'studio' | 'preview' | 'json';
export type WorkflowAction = 'submit' | 'approve' | 'reject' | 'publish';

@Component({
  selector: 'll-block-toolbar',
  imports: [UiCard, UiIcon, UiBadge, UiButton, UiAlert, TranslatePipe, DatePipe],
  templateUrl: './block-toolbar.html',
})
export class BlockToolbar {
  protected readonly store = inject(BlockEditorStore);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  readonly embeddedMode = input.required<boolean>();
  readonly busy = input.required<boolean>();
  readonly lessonDetail = input.required<LessonCmsDetailDto | null>();
  readonly viewMode = model.required<StudioViewMode>();
  readonly workflow = output<WorkflowAction>();
  readonly restore = output<string>();
  protected readonly showRevisions = signal(false);
  private readonly api = inject(LessonRevisionsApiService);
  protected readonly revisions = rxResource({
    params: () =>
      this.showRevisions() && !this.embeddedMode() ? (this.lessonDetail() ?? undefined) : undefined,
    stream: ({ params }) => this.api.getLessonRevisions(params.id),
  });
  protected reviewTone(status: string): 'success' | 'warning' | 'danger' | 'neutral' {
    switch (status) {
      case 'Approved':
        return 'success';
      case 'InReview':
        return 'warning';
      case 'Rejected':
        return 'danger';
      default:
        return 'neutral';
    }
  }
}
