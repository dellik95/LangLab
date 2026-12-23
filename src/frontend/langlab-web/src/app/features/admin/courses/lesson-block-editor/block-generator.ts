import { readDocument } from './block-document';
import { CourseStudioApiService } from '../course-studio-api.service';
import { extractApiError } from '../../../../core/api/api-error.model';
import { Component, computed, inject, input, signal, DestroyRef } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import {
  UiBadge,
  UiButton,
  UiField,
  UiIcon,
  UiModal,
  UiSelect,
  UiSelectOption,
  UiTextarea,
} from '../../../../shared/ui';
import { BlockEditorStore } from './block-editor.store';

@Component({
  selector: 'll-block-generator',
  imports: [UiModal, UiIcon, UiButton, UiBadge, UiField, UiSelect, UiTextarea, TranslatePipe],
  templateUrl: './block-generator.html',
})
export class BlockGenerator {
  protected readonly store = inject(BlockEditorStore);
  private readonly courseStudioApi = inject(CourseStudioApiService);
  private readonly i18n = inject(I18nStore);
  readonly targetLanguage = input.required<string>();
  readonly levelCode = input.required<string>();
  // Inline AI Lesson Generator state
  protected readonly aiSourceText = signal('');
  protected readonly aiAudience = signal('adults');
  protected readonly aiStyle = signal('practical');
  protected readonly aiUploadedFileName = signal<string | null>(null);
  protected readonly aiBusy = signal(false);
  protected readonly audienceOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'kids', label: this.i18n.translate('editor.kids') },
    { value: 'teens', label: this.i18n.translate('editor.teens') },
    { value: 'adults', label: this.i18n.translate('editor.adults') },
    { value: 'business', label: this.i18n.translate('editor.business') },
  ]);

  protected readonly styleOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'playful', label: this.i18n.translate('editor.playful') },
    { value: 'practical', label: this.i18n.translate('editor.practical') },
    { value: 'travel-culture', label: this.i18n.translate('editor.travel') },
    { value: 'academic', label: this.i18n.translate('editor.academic') },
  ]);

  private readonly destroy = inject(DestroyRef);
  protected async onAiFileSelected(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (this.aiBusy() || !file) return;
    this.aiBusy.set(true);
    this.store.feedback.set(null);
    try {
      const extracted = await firstValueFrom(this.courseStudioApi.extractStudioSource(file));
      if (this.destroy.destroyed) return;
      this.aiUploadedFileName.set(
        `${extracted.fileName} (${extracted.unitCount} ${extracted.unitLabel})`,
      );
      this.aiSourceText.set(extracted.extractedText);
      this.store.feedbackTone.set('info');
      this.store.feedback.set(
        this.i18n.translate('editor.extracted', {
          count: extracted.characterCount,
          name: extracted.fileName,
        }),
      );
    } catch (err: unknown) {
      if (!this.destroy.destroyed) this.handleError(err);
    } finally {
      this.aiBusy.set(false);
      input.value = '';
    }
  }

  protected async generateBlocksWithAi(): Promise<void> {
    if (this.aiBusy() || !this.aiSourceText().trim()) return;
    this.aiBusy.set(true);
    this.store.feedback.set(null);
    try {
      const before = this.store.contentJson();
      const res = await firstValueFrom(
        this.courseStudioApi.generateLessonBlocks({
          topicOrTitle: this.store.title().trim() || this.i18n.translate('editor.lesson'),
          sourceText: this.aiSourceText().trim(),
          targetLanguage: this.targetLanguage(),
          instructionLocale: this.i18n.locale(),
          levelCode: this.levelCode(),
          targetAudience: this.aiAudience(),
          pedagogicalStyle: this.aiStyle(),
          existingHandbookJson: this.store.contentJson().trim() || null,
        }),
      );
      if (this.destroy.destroyed || before !== this.store.contentJson()) return;
      if (!res.contentJson?.trim() || !readDocument(res.contentJson, res.title)) {
        this.store.feedbackTone.set('error');
        this.store.feedback.set(this.i18n.translate('editor.invalidDocument'));
        return;
      }
      if (!this.store.title().trim()) this.store.title.set(res.title);
      if (!this.store.summary().trim()) this.store.summary.set(res.summary);
      if (!this.store.replaceFromJson(res.contentJson, res.title)) {
        this.store.feedbackTone.set('error');
        this.store.feedback.set(this.i18n.translate('editor.invalidDocument'));
        return;
      }
      this.store.showAiGenerator.set(false);
      this.store.feedbackTone.set('success');
      this.store.feedback.set(this.i18n.translate('editor.generated', { model: res.modelName }));
    } catch (err: unknown) {
      if (!this.destroy.destroyed) this.handleError(err);
    } finally {
      this.aiBusy.set(false);
    }
  }
  private handleError(err: unknown): void {
    this.store.feedbackTone.set('error');
    this.store.feedback.set(extractApiError(err, this.i18n.translate('editor.error')));
  }
}
