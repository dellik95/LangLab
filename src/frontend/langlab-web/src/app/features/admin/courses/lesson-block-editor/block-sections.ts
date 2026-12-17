import {
  CdkDrag,
  CdkDragDrop,
  CdkDragHandle,
  CdkDropList,
  moveItemInArray,
} from '@angular/cdk/drag-drop';
import { Component, inject, output } from '@angular/core';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { HandbookBlockKind } from '../../../../shared/ui/lesson-handbook/handbook.models';
import { UiBadge, UiButton, UiIcon, UiIconName, UiInput } from '../../../../shared/ui';
import {
  blockKindIcon,
  cloneHandbookEditable,
  createEmptyHandbookDocument,
  EditableHandbookBlock,
} from './lesson-block-studio.helpers';
import { BlockEditorStore } from './block-editor.store';
import { duplicateBlock, moveBlock } from './block-document';
import { BlockFields } from './block-fields';

@Component({
  selector: 'll-block-sections',
  imports: [
    UiIcon,
    UiBadge,
    UiInput,
    UiButton,
    BlockFields,
    TranslatePipe,
    CdkDropList,
    CdkDrag,
    CdkDragHandle,
  ],
  templateUrl: './block-sections.html',
})
export class BlockSections {
  protected readonly store = inject(BlockEditorStore);
  private readonly i18n = inject(I18nStore);
  protected iconForKind(kind: HandbookBlockKind): UiIconName {
    return blockKindIcon(kind);
  }

  readonly add = output<{ kind: HandbookBlockKind; section: number; index: number }>();

  protected addSection(): void {
    this.store.edit((doc) => {
      const n = doc.sections.length + 1;
      const title = this.i18n.translate('editor.sectionName', { index: n });
      const section = cloneHandbookEditable(createEmptyHandbookDocument(title)).sections[0];
      section.label = String(n).padStart(2, '0');
      doc.sections.push(section);
      this.store.activeSectionIndex.set(doc.sections.length - 1);
      this.store.selectedId.set(section.blocks[0].id);
    });
  }

  protected removeSection(secIdx: number): void {
    if (this.store.doc().sections.length <= 1) return;
    this.store.edit((d) => {
      d.sections.splice(secIdx, 1);
    });
    this.store.activeSectionIndex.set(
      Math.max(0, Math.min(this.store.activeSectionIndex(), this.store.doc().sections.length - 1)),
    );
  }

  protected onDropSection(event: CdkDragDrop<unknown>): void {
    if (event.previousIndex === event.currentIndex) return;
    this.store.edit((d) => {
      const active = d.sections[this.store.activeSectionIndex()];
      moveItemInArray(d.sections, event.previousIndex, event.currentIndex);
      this.store.activeSectionIndex.set(d.sections.indexOf(active));
    });
  }

  protected updateSectionField(
    secIdx: number,
    field: 'label' | 'title' | 'description',
    value: string,
  ): void {
    this.store.edit((d) => {
      if (d.sections[secIdx]) {
        d.sections[secIdx][field] = value;
      }
    });
  }

  // --- Palette & Drag-and-Drop Block operations ---
  protected onDropBlock(secIdx: number, event: CdkDragDrop<EditableHandbookBlock[]>): void {
    // Dropped directly from the Block Palette!
    if (event.previousContainer.id === 'studio-palette-list') {
      const kind = event.item.data as HandbookBlockKind | undefined;
      if (kind) {
        this.add.emit({ kind, section: secIdx, index: event.currentIndex });
      }
      return;
    }

    const from = this.store.sectionDropListIds().indexOf(event.previousContainer.id);
    if (from < 0) return;
    this.store.edit((doc) => moveBlock(doc, from, event.previousIndex, secIdx, event.currentIndex));
    this.store.activeSectionIndex.set(secIdx);
  }

  protected moveBlock(section: number, index: number, direction: -1 | 1) {
    this.store.edit((doc) => moveBlock(doc, section, index, section, index + direction));
  }

  protected duplicateBlock(section: number, index: number) {
    this.store.edit((doc) => {
      const title = this.i18n.translate('editor.copy', {
        title: doc.sections[section].blocks[index].title,
      });
      this.store.selectedId.set(duplicateBlock(doc, section, index, title).id);
    });
  }

  protected removeBlock(secIdx: number, blkIdx: number): void {
    this.store.edit((d) => {
      d.sections[secIdx]?.blocks.splice(blkIdx, 1);
    });
  }

  protected toggleBlockExpanded(blockId: string): void {
    this.store.selectedId.update((curr) => (curr === blockId ? null : blockId));
  }
  // Alphabet letters on Section
  protected addAlphabetLetter(secIdx: number): void {
    this.store.edit((d) => {
      d.sections[secIdx].letters.push({
        letter: '',
        name: '',
        word: '',
        translation: '',
        note: '',
      });
    });
  }

  protected updateAlphabetLetter(
    secIdx: number,
    lIdx: number,
    field: 'letter' | 'name' | 'word' | 'translation' | 'note',
    value: string,
  ): void {
    this.store.edit((d) => {
      d.sections[secIdx].letters[lIdx][field] = value;
    });
  }

  protected removeAlphabetLetter(secIdx: number, lIdx: number): void {
    this.store.edit((d) => {
      d.sections[secIdx].letters.splice(lIdx, 1);
    });
  }
}
