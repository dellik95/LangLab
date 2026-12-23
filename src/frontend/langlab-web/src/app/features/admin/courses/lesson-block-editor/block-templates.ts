import { CourseStudioApiService } from '../course-studio-api.service';
import { extractApiError } from '../../../../core/api/api-error.model';
import { Component, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { UiButton, UiField, UiIcon, UiInput, UiModal } from '../../../../shared/ui';
import { blockKindIcon } from './lesson-block-studio.helpers';
import { BlockEditorStore } from './block-editor.store';
import { writeBlock } from './block-document';

@Component({
  selector: 'll-block-templates',
  imports: [UiButton, UiModal, UiIcon, UiField, UiInput, TranslatePipe],
  templateUrl: './block-templates.html',
})
export class BlockTemplates {
  protected readonly store = inject(BlockEditorStore);
  private readonly courseStudioApi = inject(CourseStudioApiService);
  private readonly i18n = inject(I18nStore);
  private readonly destroy = inject(DestroyRef);

  readonly targetLanguage = input.required<string>();
  readonly templateSaved = output<void>();

  protected readonly newTemplateName = signal('');
  protected readonly newTemplateDesc = signal('');
  protected readonly busy = signal(false);

  constructor() {
    effect(() => {
      this.newTemplateName.set(this.store.saveTemplateModalBlock()?.title ?? '');
      this.newTemplateDesc.set('');
    });
  }

  protected async confirmSaveTemplate(): Promise<void> {
    const blk = this.store.saveTemplateModalBlock();
    if (this.busy() || !blk || !this.newTemplateName().trim()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(
        this.courseStudioApi.createBlockTemplate({
          name: this.newTemplateName().trim(),
          description: this.newTemplateDesc().trim() || null,
          category: blk.kind,
          iconName: blockKindIcon(blk.kind),
          targetLanguage: this.targetLanguage(),
          blockJson: JSON.stringify(writeBlock(blk)),
        }),
      );
      if (this.destroy.destroyed || this.store.saveTemplateModalBlock() !== blk) return;
      this.store.saveTemplateModalBlock.set(null);
      this.templateSaved.emit();
      this.store.feedbackTone.set('success');
      this.store.feedback.set(this.i18n.translate('editor.savedTemplate'));
    } catch (err: unknown) {
      if (!this.destroy.destroyed) {
        this.store.feedbackTone.set('error');
        this.store.feedback.set(extractApiError(err, this.i18n.translate('editor.error')));
      }
    } finally {
      this.busy.set(false);
    }
  }
}
