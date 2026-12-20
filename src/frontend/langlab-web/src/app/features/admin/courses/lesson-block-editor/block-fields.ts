import { Component, computed, inject, input } from '@angular/core';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { HandbookCalloutTone } from '../../../../shared/ui/lesson-handbook/handbook.models';
import {
  UiButton,
  UiField,
  UiIcon,
  UiInput,
  UiRichTextEditor,
  UiSelect,
  UiSelectOption,
} from '../../../../shared/ui';
import { EditableHandbookBlock } from './lesson-block-studio.helpers';
import { BlockEditorStore } from './block-editor.store';

@Component({
  selector: 'll-block-fields',
  imports: [UiField, UiInput, UiButton, UiIcon, UiRichTextEditor, UiSelect, TranslatePipe],
  templateUrl: './block-fields.html',
})
export class BlockFields {
  protected readonly store = inject(BlockEditorStore);
  private readonly i18n = inject(I18nStore);
  readonly block = input.required<EditableHandbookBlock>();

  protected readonly calloutToneOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'tip', label: this.i18n.translate('editor.hint') },
    { value: 'culture', label: this.i18n.translate('editor.culture') },
    { value: 'grammar', label: this.i18n.translate('editor.grammar') },
    { value: 'warning', label: this.i18n.translate('editor.warning') },
  ]);

  protected readonly mediaKindOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'image', label: this.i18n.translate('editor.image') },
    { value: 'audio', label: this.i18n.translate('editor.audio') },
    { value: 'video', label: this.i18n.translate('editor.video') },
  ]);

  protected updateBlockTitle(value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.title = value;
    });
  }

  protected addBlockNote(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.notes.push('');
    });
  }

  protected updateBlockNote(noteIdx: number, value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.notes[noteIdx] = value;
    });
  }

  protected removeBlockNote(noteIdx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.notes.splice(noteIdx, 1);
    });
  }

  // Vocabulary / Examples
  protected addExample(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.examples.push({ target: '', translation: '', phonetics: '', ipa: '' });
    });
  }

  protected updateExample(
    exIdx: number,
    field: 'target' | 'translation' | 'phonetics' | 'ipa',
    value: string,
  ): void {
    this.store.editBlock(this.block().id, (block) => {
      block.examples[exIdx][field] = value;
    });
  }

  protected removeExample(exIdx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.examples.splice(exIdx, 1);
    });
  }

  // Dialogue
  protected addDialogueLine(): void {
    this.store.editBlock(this.block().id, (block) => {
      const list = block.dialogue;
      list.push({ speaker: '', target: '', translation: '', note: '' });
    });
  }

  protected updateDialogueLine(
    dIdx: number,
    field: 'speaker' | 'target' | 'translation' | 'note',
    value: string,
  ): void {
    this.store.editBlock(this.block().id, (block) => {
      block.dialogue[dIdx][field] = value;
    });
  }

  protected removeDialogueLine(dIdx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.dialogue.splice(dIdx, 1);
    });
  }

  // Callout
  protected ensureCallout(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.callout ??= { tone: 'tip', title: this.i18n.translate('editor.hint'), body: '' };
    });
  }

  protected updateCallout(field: 'tone' | 'title' | 'body', value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.callout ??= { tone: 'tip', title: '', body: '' };
      if (field === 'tone') {
        block.callout = { ...block.callout, tone: value as HandbookCalloutTone };
      } else {
        block.callout = { ...block.callout, [field]: value };
      }
    });
  }

  protected removeCallout(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.callout = null;
    });
  }

  // Media
  protected ensureMedia(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.media ??= { mediaKind: 'image', url: '', caption: '', altText: '' };
    });
  }

  protected updateMedia(field: 'mediaKind' | 'url' | 'caption' | 'altText', value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.media ??= { mediaKind: 'image', url: '', caption: '', altText: '' };
      if (field === 'mediaKind') {
        block.media = { ...block.media, mediaKind: value as 'image' | 'audio' | 'video' };
      } else {
        block.media = { ...block.media, [field]: value };
      }
    });
  }

  // Tables
  protected addTable(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.tables.push({
        headers: [
          this.i18n.translate('editor.columnName', { index: '1' }),
          this.i18n.translate('editor.columnName', { index: '2' }),
        ],
        rows: [
          [
            this.i18n.translate('editor.cell', { index: '1' }),
            this.i18n.translate('editor.cell', { index: '2' }),
          ],
        ],
      });
    });
  }

  protected updateTableHeader(tIdx: number, hIdx: number, value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.tables[tIdx].headers[hIdx] = value;
    });
  }

  protected updateTableCell(tIdx: number, rIdx: number, cIdx: number, value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.tables[tIdx].rows[rIdx][cIdx] = value;
    });
  }

  protected addTableRow(tIdx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      const tbl = block.tables[tIdx];
      tbl.rows.push(tbl.headers.map(() => ''));
    });
  }

  protected addTableColumn(tIdx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      const tbl = block.tables[tIdx];
      tbl.headers.push(this.i18n.translate('editor.columnName', { index: tbl.headers.length + 1 }));
      tbl.rows.forEach((r) => r.push(''));
    });
  }

  protected removeTableRow(tIdx: number, rIdx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.tables[tIdx].rows.splice(rIdx, 1);
    });
  }
}
