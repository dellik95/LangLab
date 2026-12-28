import { Component, computed, inject, input, model, signal, viewChild } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../core/api/api-error.model';
import {
  type ContentIssueAttachmentDto,
  LessonReportsApiService,
} from '../../core/content/lesson-reports-api.service';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiRichTextEditor,
  UiScreenshotUploader,
  UiSelect,
  type UiSelectOption,
} from '../../shared/ui';
import { richTextToPlainText } from '../../shared/ui/rich-text/rich-text.utils';

@Component({
  selector: 'll-lesson-report',
  imports: [
    TranslatePipe,
    UiAlert,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiRichTextEditor,
    UiScreenshotUploader,
    UiSelect,
  ],
  templateUrl: './lesson-report.html',
})
export class LessonReport {
  readonly lessonId = input.required<string>();
  readonly showIssueForm = model(false);

  private readonly lessonReportsApi = inject(LessonReportsApiService);
  private readonly i18n = inject(I18nStore);
  private readonly uploader = viewChild(UiScreenshotUploader);

  protected readonly errorMessage = signal<string | null>(null);
  protected readonly issueCategory = signal('Typo');
  protected readonly issueDescription = signal('');
  protected readonly attachments = signal<readonly ContentIssueAttachmentDto[]>([]);
  protected readonly uploadingScreenshot = signal(false);
  protected readonly submittingIssue = signal(false);
  protected readonly issueSubmittedNotice = signal<string | null>(null);

  protected readonly canSubmit = computed(
    () =>
      !this.submittingIssue() &&
      !this.uploadingScreenshot() &&
      richTextToPlainText(this.issueDescription()).length >= 5,
  );

  protected readonly issueCategoryOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'Typo', label: this.i18n.translate('controls.typo') },
    { value: 'Translation', label: this.i18n.translate('controls.translation') },
    { value: 'Audio', label: this.i18n.translate('controls.audio') },
    { value: 'Exercise', label: this.i18n.translate('controls.exercise') },
  ]);

  protected onPastedImage(file: File): void {
    this.uploader()?.validateAndEmit([file]);
  }

  protected async uploadScreenshots(files: readonly File[]): Promise<void> {
    const id = this.lessonId();
    if (!id || files.length === 0 || this.uploadingScreenshot()) return;

    this.uploadingScreenshot.set(true);
    this.errorMessage.set(null);
    try {
      for (const file of files) {
        const uploaded = await firstValueFrom(
          this.lessonReportsApi.uploadIssueScreenshot(id, file),
        );
        this.attachments.update((list) => [...list, uploaded]);
      }
    } catch (err: unknown) {
      this.errorMessage.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.uploadingScreenshot.set(false);
    }
  }

  protected removeAttachment(mediaId: string): void {
    this.attachments.update((list) => list.filter((item) => item.mediaId !== mediaId));
  }

  protected async submitLessonIssue(): Promise<void> {
    const id = this.lessonId();
    const desc = this.issueDescription().trim();
    if (!id || !this.canSubmit()) return;

    this.submittingIssue.set(true);
    this.errorMessage.set(null);
    this.issueSubmittedNotice.set(null);
    try {
      await firstValueFrom(
        this.lessonReportsApi.reportStudentLessonIssue(
          id,
          this.issueCategory(),
          desc,
          this.attachments().map((a) => a.mediaId),
        ),
      );
      this.issueDescription.set('');
      this.attachments.set([]);
      this.showIssueForm.set(false);
      this.issueSubmittedNotice.set(this.i18n.translate('notices.reported'));
    } catch (err: unknown) {
      this.errorMessage.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.submittingIssue.set(false);
    }
  }
}
