import { Component, computed, inject, input, model, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { LessonReportsApiService } from '../../core/content/lesson-reports-api.service';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiAlert, UiButton, UiCard, UiField, UiIcon, UiSelect, UiSelectOption, UiTextarea } from '../../shared/ui';

@Component({
  selector: 'll-lesson-report',
  imports: [TranslatePipe, UiAlert, UiButton, UiCard, UiField, UiIcon, UiSelect, UiTextarea],
  templateUrl: './lesson-report.html',
})
export class LessonReport {
  readonly lessonId = input.required<string>();
  readonly showIssueForm = model(false);
  protected readonly failed = signal(false);
  private readonly lessonReportsApi = inject(LessonReportsApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly issueCategory = signal('Typo');
  protected readonly issueDescription = signal('');
  protected readonly submittingIssue = signal(false);
  protected readonly issueSubmittedNotice = signal<string | null>(null);
  protected readonly issueCategoryOptions = computed<readonly UiSelectOption[]>(() =>
    [
          { value: 'Typo', label: this.i18n.translate('controls.typo') },
          { value: 'Translation', label: this.i18n.translate('controls.translation') },
          { value: 'Audio', label: this.i18n.translate('controls.audio') },
          { value: 'Exercise', label: this.i18n.translate('controls.exercise') },
        ],
  );

  protected async submitLessonIssue(): Promise<void> {
    const id = this.lessonId();
    const desc = this.issueDescription().trim();
    if (!id || desc.length < 5 || this.submittingIssue()) return;
    this.submittingIssue.set(true);
    this.failed.set(false);
    this.issueSubmittedNotice.set(null);
    try {
      await firstValueFrom(this.lessonReportsApi.reportStudentLessonIssue(id, this.issueCategory(), desc));
      this.issueDescription.set('');
      this.showIssueForm.set(false);
      this.issueSubmittedNotice.set(
        this.i18n.translate('notices.reported'),
      );
    } catch {
      this.failed.set(true);
    } finally {
      this.submittingIssue.set(false);
    }
  }
}
