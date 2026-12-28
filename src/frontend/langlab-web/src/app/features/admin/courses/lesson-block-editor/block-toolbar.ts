import { LessonCmsDetailDto } from '../lesson-editing-api.service';
import { LessonRevisionsApiService } from '../lesson-revisions-api.service';
import { DatePipe } from '@angular/common';
import { Component, inject, input, output, signal } from '@angular/core';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon } from '../../../../shared/ui';
import { rxResource } from '@angular/core/rxjs-interop';
import { BlockEditorStore, type BuilderViewport } from './block-editor.store';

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
  readonly workflow = output<WorkflowAction>();
  readonly save = output<void>();
  readonly restore = output<string>();

  protected readonly showRevisions = signal(false);
  private readonly api = inject(LessonRevisionsApiService);
  protected readonly revisions = rxResource({
    params: () =>
      this.showRevisions() && !this.embeddedMode() ? (this.lessonDetail() ?? undefined) : undefined,
    stream: ({ params }) => this.api.getLessonRevisions(params.id),
  });

  protected readonly viewports: readonly { readonly id: BuilderViewport; readonly labelKey: string }[] = [
    { id: 'desktop', labelKey: 'builder.viewportDesktop' },
    { id: 'tablet', labelKey: 'builder.viewportTablet' },
    { id: 'mobile', labelKey: 'builder.viewportMobile' },
  ];

  protected statusLabelKey(status: string): string {
    if (status === 'Published') return 'admin.statusPublished';
    if (status === 'Archived') return 'admin.statusArchived';
    return 'admin.statusDraft';
  }

  protected reviewStatusLabelKey(status: string): string {
    switch (status) {
      case 'Approved':
        return 'admin.reviewStatusApproved';
      case 'InReview':
        return 'admin.reviewStatusInReview';
      case 'Rejected':
        return 'admin.reviewStatusRejected';
      default:
        return 'admin.reviewStatusDraft';
    }
  }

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
