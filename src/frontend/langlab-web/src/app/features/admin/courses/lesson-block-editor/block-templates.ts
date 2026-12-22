import { CustomBlockTemplateDto, CourseStudioApiService } from '../course-studio-api.service';
import { extractApiError } from '../../../../core/api/api-error.model';
import { Component, effect, inject, input, signal, DestroyRef } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { HandbookBlock } from '../../../../shared/ui/lesson-handbook/handbook.models';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiField,
  UiIcon,
  UiInput,
  UiModal,
} from '../../../../shared/ui';
import { blockKindIcon } from './lesson-block-studio.helpers';
import { rxResource } from '@angular/core/rxjs-interop';
import { BlockEditorStore } from './block-editor.store';
import { insertBlock, writeBlock } from './block-document';

@Component({
  selector: 'll-block-templates',
  imports: [UiAlert, UiButton, UiModal, UiIcon, UiBadge, UiField, UiInput, TranslatePipe],
  templateUrl: './block-templates.html',
})
export class BlockTemplates {
  protected readonly store = inject(BlockEditorStore);
  private readonly courseStudioApi = inject(CourseStudioApiService);
  private readonly i18n = inject(I18nStore);
  readonly targetLanguage = input.required<string>();
  protected readonly newTemplateName = signal('');
  protected readonly newTemplateDesc = signal('');
  protected readonly busy = signal(false);
  private readonly destroy = inject(DestroyRef);
  protected readonly deleting = signal<string | null>(null);
  protected readonly templatesResource = rxResource({
    params: () => (this.store.showTemplatesDrawer() ? this.targetLanguage() : undefined),
    stream: ({ params }) => this.courseStudioApi.listBlockTemplates(params),
  });

  constructor() {
    effect(() => {
      this.newTemplateName.set(this.store.saveTemplateModalBlock()?.title ?? '');
      this.newTemplateDesc.set('');
    });
  }

  protected insertFromCustomTemplate(tpl: CustomBlockTemplateDto) {
    try {
      const block = JSON.parse(tpl.blockJson) as HandbookBlock;
      this.store.edit((doc) => {
        const created = insertBlock(doc, this.store.activeSectionIndex(), block);
        this.store.selectedId.set(created.id);
      });
      this.store.showTemplatesDrawer.set(false);
    } catch (error) {
      this.handleError(error);
    }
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
      this.templatesResource.reload();
      this.store.feedbackTone.set('success');
      this.store.feedback.set(this.i18n.translate('editor.savedTemplate'));
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async deleteCustomTemplate(id: string) {
    if (this.deleting() || !confirm(this.i18n.translate('editor.deleteTemplate'))) return;
    this.deleting.set(id);
    try {
      await firstValueFrom(this.courseStudioApi.deleteBlockTemplate(id));
      if (!this.destroy.destroyed) this.templatesResource.reload();
    } catch (error) {
      this.handleError(error);
    } finally {
      this.deleting.set(null);
    }
  }

  private handleError(err: unknown): void {
    if (this.destroy.destroyed) return;
    this.store.feedbackTone.set('error');
    this.store.feedback.set(extractApiError(err, this.i18n.translate('editor.error')));
  }
}
