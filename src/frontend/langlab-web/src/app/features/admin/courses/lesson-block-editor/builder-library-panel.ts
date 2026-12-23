import { CdkDrag, CdkDropList } from '@angular/cdk/drag-drop';
import { Component, computed, DestroyRef, inject, input, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../../core/api/api-error.model';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import type {
  HandbookBlock,
  HandbookBlockKind,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import { UiAlert, UiBadge, UiButton, UiIcon, UiInput } from '../../../../shared/ui';
import { CourseStudioApiService, type CustomBlockTemplateDto } from '../course-studio-api.service';
import { BlockEditorStore } from './block-editor.store';
import {
  blockKindIcon,
  blockKindLabelKey,
  BUILT_IN_STARTER_TEMPLATES,
  PALETTE_CATEGORIES,
  STUDIO_BLOCK_PALETTE,
  type StarterTemplatePreset,
} from './lesson-block-studio.helpers';

export type LibraryDragPayload =
  | { readonly type: 'block'; readonly kind: HandbookBlockKind }
  | { readonly type: 'starter'; readonly templateId: string }
  | { readonly type: 'custom'; readonly blocks: readonly HandbookBlock[] };

@Component({
  selector: 'll-builder-library-panel',
  imports: [
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiIcon,
    UiInput,
    CdkDropList,
    CdkDrag,
  ],
  templateUrl: './builder-library-panel.html',
})
export class BuilderLibraryPanel {
  protected readonly store = inject(BlockEditorStore);
  private readonly courseStudioApi = inject(CourseStudioApiService);
  private readonly i18n = inject(I18nStore);
  private readonly destroy = inject(DestroyRef);

  readonly targetLanguage = input.required<string>();
  readonly insertKind = output<HandbookBlockKind>();
  readonly insertStarter = output<StarterTemplatePreset>();
  readonly insertCustomBlocks = output<readonly HandbookBlock[]>();
  readonly jumpToElement = output<string>();

  protected readonly search = signal('');
  protected readonly deletingId = signal<string | null>(null);
  protected readonly blockKindIcon = blockKindIcon;
  protected readonly blockKindLabelKey = blockKindLabelKey;

  protected readonly customTemplates = rxResource({
    params: () => (this.store.leftTab() === 'templates' ? this.targetLanguage() : undefined),
    stream: ({ params }) => this.courseStudioApi.listBlockTemplates(params),
  });

  protected readonly categorizedComponents = computed(() => {
    const q = this.search().trim().toLowerCase();
    return PALETTE_CATEGORIES.map((cat) => {
      const items = STUDIO_BLOCK_PALETTE.filter((item) => {
        if (item.category !== cat.id) return false;
        if (!q) return true;
        const label = this.i18n.translate(item.labelKey).toLowerCase();
        const desc = this.i18n.translate(item.descKey).toLowerCase();
        return (
          label.includes(q) ||
          desc.includes(q) ||
          item.kind.includes(q) ||
          item.keywords.some((kw) => kw.includes(q))
        );
      });
      return { ...cat, items };
    }).filter((group) => group.items.length > 0);
  });

  protected readonly filteredStarters = computed(() => {
    const q = this.search().trim().toLowerCase();
    if (!q) return BUILT_IN_STARTER_TEMPLATES;
    return BUILT_IN_STARTER_TEMPLATES.filter((tpl) => {
      const label = this.i18n.translate(tpl.labelKey).toLowerCase();
      const desc = this.i18n.translate(tpl.descKey).toLowerCase();
      return label.includes(q) || desc.includes(q);
    });
  });

  protected readonly filteredCustomTemplates = computed(() => {
    const list = this.customTemplates.value() ?? [];
    const q = this.search().trim().toLowerCase();
    if (!q) return list;
    return list.filter(
      (tpl) =>
        tpl.name.toLowerCase().includes(q) ||
        (tpl.description?.toLowerCase().includes(q) ?? false) ||
        tpl.category.toLowerCase().includes(q),
    );
  });

  protected dragDataForKind(kind: HandbookBlockKind): LibraryDragPayload {
    return { type: 'block', kind };
  }

  protected dragDataForStarter(tpl: StarterTemplatePreset): LibraryDragPayload {
    return { type: 'starter', templateId: tpl.id };
  }

  protected dragDataForCustom(tpl: CustomBlockTemplateDto): LibraryDragPayload {
    try {
      const parsed = JSON.parse(tpl.blockJson) as HandbookBlock | HandbookBlock[];
      return { type: 'custom', blocks: Array.isArray(parsed) ? parsed : [parsed] };
    } catch {
      return { type: 'custom', blocks: [] };
    }
  }

  protected onInsertCustom(tpl: CustomBlockTemplateDto): void {
    try {
      const parsed = JSON.parse(tpl.blockJson) as HandbookBlock | HandbookBlock[];
      this.insertCustomBlocks.emit(Array.isArray(parsed) ? parsed : [parsed]);
    } catch (error) {
      this.store.feedbackTone.set('error');
      this.store.feedback.set(extractApiError(error, this.i18n.translate('editor.error')));
    }
  }

  protected async deleteCustomTemplate(id: string): Promise<void> {
    if (this.deletingId() || !confirm(this.i18n.translate('editor.deleteTemplate'))) return;
    this.deletingId.set(id);
    try {
      await firstValueFrom(this.courseStudioApi.deleteBlockTemplate(id));
      if (!this.destroy.destroyed) this.customTemplates.reload();
    } catch (error) {
      if (!this.destroy.destroyed) {
        this.store.feedbackTone.set('error');
        this.store.feedback.set(extractApiError(error, this.i18n.translate('editor.error')));
      }
    } finally {
      this.deletingId.set(null);
    }
  }

  protected selectOutlineHeader(): void {
    this.store.selectHeader();
    this.jumpToElement.emit('builder-canvas-header');
  }

  protected selectOutlineSection(sectionId: string): void {
    this.store.selectSection(sectionId);
    this.jumpToElement.emit('builder-canvas-sec-' + sectionId);
  }

  protected selectOutlineBlock(sectionId: string, blockId: string): void {
    this.store.selectBlock(sectionId, blockId);
    this.jumpToElement.emit('builder-canvas-blk-' + blockId);
  }

  reloadCustomTemplates(): void {
    this.customTemplates.reload();
  }
}
