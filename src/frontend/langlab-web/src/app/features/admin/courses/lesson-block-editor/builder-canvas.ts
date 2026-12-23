import {
  CdkDrag,
  CdkDragDrop,
  CdkDragHandle,
  CdkDropList,
  moveItemInArray,
} from '@angular/cdk/drag-drop';
import { Component, computed, inject, input, output } from '@angular/core';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import {
  EMPTY_PROGRESS_STATE,
  type HandbookBlock,
  type HandbookBlockKind,
  type HandbookDocument,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import { prepareHandbook, score } from '../../../../shared/ui/lesson-handbook/handbook-progress';
import type { HandbookView } from '../../../../shared/ui/lesson-handbook/handbook-part';
import {
  blockGridSpanClass,
  sectionBlocksGridClass,
  sectionSurfaceClass,
} from '../../../../shared/ui/lesson-handbook/handbook-layout.helpers';
import { HandbookHeader } from '../../../../shared/ui/lesson-handbook/handbook-header';
import { UiHandbookBlockView } from '../../../../shared/ui/lesson-handbook/handbook-block-view';
import { HandbookSummary } from '../../../../shared/ui/lesson-handbook/handbook-summary';
import { UiBadge, UiButton, UiIcon } from '../../../../shared/ui';
import { BlockEditorStore } from './block-editor.store';
import {
  createEditableSection,
  duplicateBlock,
  duplicateSection,
  insertBlock,
  insertBlocks,
  moveBlock,
} from './block-document';
import {
  blockKindIcon,
  blockKindLabelKey,
  BUILT_IN_STARTER_TEMPLATES,
  createDefaultBlock,
  type EditableHandbookBlock,
  type EditableHandbookSection,
} from './lesson-block-studio.helpers';
import { BuilderInsertPopover } from './builder-insert-popover';
import type { LibraryDragPayload } from './builder-library-panel';

@Component({
  selector: 'll-builder-canvas',
  imports: [
    TranslatePipe,
    UiBadge,
    UiButton,
    UiIcon,
    HandbookHeader,
    UiHandbookBlockView,
    HandbookSummary,
    BuilderInsertPopover,
    CdkDropList,
    CdkDrag,
    CdkDragHandle,
  ],
  templateUrl: './builder-canvas.html',
})
export class BuilderCanvas {
  protected readonly store = inject(BlockEditorStore);
  private readonly i18n = inject(I18nStore);

  readonly lessonId = input.required<string>();
  readonly targetLanguage = input.required<string>();
  readonly moduleTitle = input<string>('');
  readonly insertKindAt = output<{ kind: HandbookBlockKind; section: number; index: number }>();

  protected readonly sectionSurfaceClass = sectionSurfaceClass;
  protected readonly sectionBlocksGridClass = sectionBlocksGridClass;
  protected readonly blockGridSpanClass = blockGridSpanClass;
  protected readonly blockKindIcon = blockKindIcon;
  protected readonly blockKindLabelKey = blockKindLabelKey;

  protected readonly handbookDoc = computed<HandbookDocument>(() => ({
    ...this.store.doc(),
    practice: null,
    quiz: [],
    reviewLists: [],
    mission: null,
  }));

  protected readonly handbookView = computed<HandbookView>(() => {
    const model = prepareHandbook(this.handbookDoc());
    const session = { state: EMPTY_PROGRESS_STATE, completed: false };
    return {
      mode: 'preview',
      lessonId: this.lessonId(),
      language: this.targetLanguage(),
      model,
      session,
      score: score(model, session),
      phonetics: true,
    };
  });

  protected readonly canvasFrameClass = computed(() => {
    switch (this.store.viewport()) {
      case 'mobile':
        return 'max-w-[390px] mx-auto rounded-[2rem] border-4 border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3 shadow-md transition-all';
      case 'tablet':
        return 'max-w-[768px] mx-auto rounded-3xl border-2 border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-4 shadow-sm transition-all';
      default:
        return 'w-full max-w-[1240px] 2xl:max-w-[1440px] mx-auto transition-all';
    }
  });

  protected isHeaderSelected(): boolean {
    return this.store.selection().kind === 'header';
  }

  protected isSectionSelected(sectionId: string): boolean {
    const sel = this.store.selection();
    return sel.kind === 'section' && sel.sectionId === sectionId;
  }

  protected isBlockSelected(blockId: string): boolean {
    return this.store.selectedId() === blockId;
  }

  protected isInsertOpen(sectionIndex: number, blockIndex: number): boolean {
    const anchor = this.store.quickInsertAnchor();
    return anchor?.sectionIndex === sectionIndex && anchor?.blockIndex === blockIndex;
  }

  protected toggleQuickInsert(sectionIndex: number, blockIndex: number, event: Event): void {
    event.stopPropagation();
    if (this.isInsertOpen(sectionIndex, blockIndex)) {
      this.store.quickInsertAnchor.set(null);
    } else {
      this.store.quickInsertAnchor.set({ sectionIndex, blockIndex });
    }
  }

  protected onQuickPick(sectionIndex: number, blockIndex: number, kind: HandbookBlockKind): void {
    this.store.quickInsertAnchor.set(null);
    this.insertKindAt.emit({ kind, section: sectionIndex, index: blockIndex });
  }

  protected updateSectionField(sectionId: string, field: 'title' | 'description', value: string): void {
    this.store.editSection(sectionId, (sec) => {
      sec[field] = value;
    });
  }

  protected updateBlockTitle(blockId: string, value: string): void {
    this.store.editBlock(blockId, (blk) => {
      blk.title = value;
    });
  }

  protected addSection(): void {
    this.store.edit((doc) => {
      const idx = doc.sections.length;
      const title = this.i18n.translate('editor.sectionName', { index: idx + 1 });
      const section = createEditableSection(idx, title);
      doc.sections.push(section);
      const firstBlock = insertBlock(doc, idx, createDefaultBlock('theory'));
      this.store.activeSectionIndex.set(idx);
      this.store.selection.set({ kind: 'block', sectionId: section.id, blockId: firstBlock.id });
    });
  }

  protected duplicateSectionAt(secIdx: number, event: Event): void {
    event.stopPropagation();
    this.store.edit((doc) => {
      const src = doc.sections[secIdx];
      const title = this.i18n.translate('editor.copy', {
        title: src.title || this.i18n.translate('editor.sectionName', { index: secIdx + 1 }),
      });
      const copy = duplicateSection(doc, secIdx, title);
      this.store.activeSectionIndex.set(secIdx + 1);
      this.store.selection.set({ kind: 'section', sectionId: copy.id });
    });
  }

  protected moveSectionBy(secIdx: number, delta: -1 | 1, event: Event): void {
    event.stopPropagation();
    const next = secIdx + delta;
    if (next < 0 || next >= this.store.doc().sections.length) return;
    this.store.edit((doc) => {
      moveItemInArray(doc.sections, secIdx, next);
      this.store.activeSectionIndex.set(next);
    });
  }

  protected removeSectionAt(secIdx: number, event: Event): void {
    event.stopPropagation();
    if (this.store.doc().sections.length <= 1) return;
    this.store.edit((doc) => {
      doc.sections.splice(secIdx, 1);
    });
    const nextIdx = Math.max(0, Math.min(secIdx, this.store.doc().sections.length - 1));
    this.store.activeSectionIndex.set(nextIdx);
    const nextSec = this.store.doc().sections[nextIdx];
    this.store.selection.set(
      nextSec ? { kind: 'section', sectionId: nextSec.id } : { kind: 'header' },
    );
  }

  protected onDropSection(event: CdkDragDrop<unknown>): void {
    if (event.previousIndex === event.currentIndex) return;
    this.store.edit((doc) => {
      const active = doc.sections[this.store.activeSectionIndex()];
      moveItemInArray(doc.sections, event.previousIndex, event.currentIndex);
      const nextIdx = doc.sections.indexOf(active);
      if (nextIdx >= 0) this.store.activeSectionIndex.set(nextIdx);
    });
  }

  protected onDropBlock(secIdx: number, event: CdkDragDrop<EditableHandbookBlock[]>): void {
    this.store.isDraggingFromLibrary.set(false);
    const prevId = event.previousContainer.id;
    if (prevId === 'studio-palette-list' || prevId === 'studio-templates-list') {
      const payload = event.item.data as LibraryDragPayload | HandbookBlockKind | undefined;
      if (!payload) return;
      if (typeof payload === 'string') {
        this.insertKindAt.emit({ kind: payload, section: secIdx, index: event.currentIndex });
        return;
      }
      if (payload.type === 'block') {
        this.insertKindAt.emit({ kind: payload.kind, section: secIdx, index: event.currentIndex });
        return;
      }
      if (payload.type === 'starter') {
        const tpl = BUILT_IN_STARTER_TEMPLATES.find((t) => t.id === payload.templateId);
        if (tpl) this.insertBlocksAt(secIdx, tpl.createBlocks(), event.currentIndex);
        return;
      }
      if (payload.type === 'custom' && payload.blocks.length > 0) {
        this.insertBlocksAt(secIdx, payload.blocks, event.currentIndex);
      }
      return;
    }

    const fromSecIdx = this.store.sectionDropListIds().indexOf(prevId);
    if (fromSecIdx < 0) return;
    if (fromSecIdx === secIdx && event.previousIndex === event.currentIndex) return;

    this.store.edit((doc) => {
      const moved = doc.sections[fromSecIdx]?.blocks[event.previousIndex];
      moveBlock(doc, fromSecIdx, event.previousIndex, secIdx, event.currentIndex);
      const targetSec = doc.sections[secIdx];
      if (moved && targetSec) {
        this.store.activeSectionIndex.set(secIdx);
        this.store.selection.set({ kind: 'block', sectionId: targetSec.id, blockId: moved.id });
      }
    });
  }

  private insertBlocksAt(sectionIdx: number, blocks: readonly HandbookBlock[], at: number): void {
    this.store.edit((doc) => {
      const created = insertBlocks(doc, sectionIdx, blocks, at);
      const targetSec = doc.sections[sectionIdx] ?? doc.sections[0];
      if (created.length > 0 && targetSec) {
        this.store.activeSectionIndex.set(sectionIdx);
        this.store.selection.set({ kind: 'block', sectionId: targetSec.id, blockId: created[0].id });
      }
    });
  }

  protected moveBlockBy(secIdx: number, blkIdx: number, delta: -1 | 1, event: Event): void {
    event.stopPropagation();
    this.store.edit((doc) => moveBlock(doc, secIdx, blkIdx, secIdx, blkIdx + delta));
  }

  protected cycleBlockColSpan(sec: EditableHandbookSection, blk: EditableHandbookBlock, event: Event): void {
    event.stopPropagation();
    const cols = sec.layout.columns;
    if (cols === 1) return;
    const order: readonly (1 | 2 | 3 | 'full')[] = cols === 3 ? [1, 2, 'full'] : [1, 'full'];
    const currentIdx = order.indexOf(blk.layout.colSpan);
    const nextSpan = order[(currentIdx + 1) % order.length];
    this.store.editBlock(blk.id, (b) => {
      b.layout.colSpan = nextSpan;
    });
  }

  protected duplicateBlockAt(secIdx: number, blkIdx: number, event: Event): void {
    event.stopPropagation();
    this.store.edit((doc) => {
      const src = doc.sections[secIdx].blocks[blkIdx];
      const title = src.title ? this.i18n.translate('editor.copy', { title: src.title }) : '';
      const copy = duplicateBlock(doc, secIdx, blkIdx, title);
      this.store.selection.set({
        kind: 'block',
        sectionId: doc.sections[secIdx].id,
        blockId: copy.id,
      });
    });
  }

  protected saveBlockAsTemplate(blk: EditableHandbookBlock, event: Event): void {
    event.stopPropagation();
    this.store.saveTemplateModalBlock.set(blk);
  }

  protected removeBlockAt(secIdx: number, blkIdx: number, event: Event): void {
    event.stopPropagation();
    const sec = this.store.doc().sections[secIdx];
    this.store.edit((doc) => {
      doc.sections[secIdx]?.blocks.splice(blkIdx, 1);
    });
    const updatedSec = this.store.doc().sections[secIdx];
    const fallbackBlock = updatedSec?.blocks[Math.min(blkIdx, (updatedSec?.blocks.length ?? 1) - 1)];
    if (fallbackBlock && sec) {
      this.store.selection.set({ kind: 'block', sectionId: sec.id, blockId: fallbackBlock.id });
    } else if (sec) {
      this.store.selection.set({ kind: 'section', sectionId: sec.id });
    }
  }
}
