import { Component, computed, inject, input } from '@angular/core';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { HandbookCalloutTone } from '../../../../shared/ui/lesson-handbook/handbook.models';
import {
  UiButton,
  UiCheckbox,
  UiField,
  UiIcon,
  UiIconPicker,
  UiInput,
  UiRichTextEditor,
  UiSelect,
  UiSelectOption,
  UiTextarea,
} from '../../../../shared/ui';
import { EditableHandbookBlock } from './lesson-block-studio.helpers';
import { BlockEditorStore, type BlockPartKind } from './block-editor.store';

@Component({
  selector: 'll-block-fields',
  imports: [
    UiField,
    UiInput,
    UiButton,
    UiCheckbox,
    UiIcon,
    UiIconPicker,
    UiRichTextEditor,
    UiSelect,
    UiTextarea,
    TranslatePipe,
  ],
  templateUrl: './block-fields.html',
})
export class BlockFields {
  protected readonly store = inject(BlockEditorStore);
  private readonly i18n = inject(I18nStore);
  readonly block = input.required<EditableHandbookBlock>();
  readonly activePart = input<BlockPartKind | null>(null);

  protected showPart(part: BlockPartKind): boolean {
    const active = this.activePart();
    return active === null || active === part;
  }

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

  protected readonly isCompositeEligible = computed(() => {
    const k = this.block().kind;
    return (
      k === 'theory' ||
      k === 'vocabulary' ||
      k === 'grammar-table' ||
      k === 'dialogue' ||
      k === 'callout' ||
      k === 'media' ||
      k === 'pronunciation' ||
      k === 'custom'
    );
  });

  protected updateBlockTitle(value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.title = value;
      if (block.reviewList) block.reviewList.title = value;
      if (block.mission) block.mission.title = value;
    });
  }

  // Notes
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
      block.dialogue.push({ speaker: '', target: '', translation: '', note: '' });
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
      block.callout ??= { tone: 'tip', icon: null, title: this.i18n.translate('editor.hint'), body: '' };
    });
  }

  protected updateCallout(field: 'tone' | 'title' | 'body' | 'icon', value: string | null): void {
    this.store.editBlock(this.block().id, (block) => {
      block.callout ??= { tone: 'tip', icon: null, title: '', body: '' };
      if (field === 'tone') {
        block.callout = { ...block.callout, tone: (value || 'tip') as HandbookCalloutTone };
      } else if (field === 'icon') {
        block.callout = { ...block.callout, icon: value || null };
      } else {
        block.callout = { ...block.callout, [field]: value ?? '' };
      }
    });
  }

  protected removeCallout(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.callout = null;
    });
    if (this.activePart() === 'callout') this.store.selectBlockPart(null);
  }

  // Media
  protected ensureMedia(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.media ??= { mediaKind: 'image', url: '', caption: '', altText: '' };
    });
    this.store.selectBlockPart('media');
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

  protected removeMedia(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.media = null;
    });
    if (this.activePart() === 'media') this.store.selectBlockPart(null);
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

  protected removeTable(tIdx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.tables.splice(tIdx, 1);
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

  // Alphabet Letters
  protected addLetter(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.letters.push({ letter: '', name: '', word: '', translation: '', note: '' });
    });
  }

  protected updateLetter(
    lIdx: number,
    field: 'letter' | 'name' | 'word' | 'translation' | 'note',
    value: string,
  ): void {
    this.store.editBlock(this.block().id, (block) => {
      block.letters[lIdx][field] = value;
    });
  }

  protected removeLetter(lIdx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.letters.splice(lIdx, 1);
    });
  }

  // Games Config
  protected updateGamesToggle(
    field:
      | 'showFlashcards'
      | 'showWordMatch'
      | 'showSentenceBuilder'
      | 'showListeningQuiz'
      | 'showWordScramble',
    checked: boolean,
  ): void {
    this.store.editBlock(this.block().id, (block) => {
      block.games ??= {
        showFlashcards: true,
        showWordMatch: true,
        showSentenceBuilder: true,
        showListeningQuiz: true,
        showWordScramble: true,
      };
      block.games[field] = checked;
    });
  }

  // Practice
  protected updatePracticeWords(csv: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.practice ??= { words: [], gaps: [], translations: [] };
      block.practice.words = csv
        .split(',')
        .map((w) => w.trim())
        .filter(Boolean);
    });
  }

  protected addGap(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.practice ??= { words: [], gaps: [], translations: [] };
      block.practice.gaps.push({ prompt: '', solution: '' });
    });
  }

  protected updateGap(idx: number, field: 'prompt' | 'solution', value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.practice?.gaps[idx]) block.practice.gaps[idx][field] = value;
    });
  }

  protected removeGap(idx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.practice?.gaps.splice(idx, 1);
    });
  }

  protected addTranslationEx(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.practice ??= { words: [], gaps: [], translations: [] };
      block.practice.translations.push({ prompt: '', solution: '' });
    });
  }

  protected updateTranslationEx(idx: number, field: 'prompt' | 'solution', value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.practice?.translations[idx]) block.practice.translations[idx][field] = value;
    });
  }

  protected removeTranslationEx(idx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.practice?.translations.splice(idx, 1);
    });
  }

  // Quiz
  protected addQuizQuestion(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.quiz.push({ prompt: '', options: ['', '', ''], answer: 0, why: '' });
    });
  }

  protected updateQuizField(idx: number, field: 'prompt' | 'why', value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.quiz[idx][field] = value;
    });
  }

  protected updateQuizOption(qIdx: number, oIdx: number, value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.quiz[qIdx].options[oIdx] = value;
    });
  }

  protected updateQuizAnswer(qIdx: number, value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.quiz[qIdx].answer = Number.parseInt(value, 10) || 0;
    });
  }

  protected removeQuizQuestion(qIdx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.quiz.splice(qIdx, 1);
    });
  }

  protected quizAnswerOptions(options: readonly string[]): readonly UiSelectOption[] {
    return options.map((opt, idx) => ({
      value: String(idx),
      label: `#${idx + 1}${opt.trim() ? ': ' + opt.trim() : ''}`,
    }));
  }

  // Review List
  protected addReviewItem(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.reviewList ??= { title: block.title, items: [] };
      block.reviewList.items.push({ term: '', meaning: '' });
    });
  }

  protected updateReviewItem(idx: number, field: 'term' | 'meaning', value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.reviewList?.items[idx]) block.reviewList.items[idx][field] = value;
    });
  }

  protected removeReviewItem(idx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.reviewList?.items.splice(idx, 1);
    });
  }

  // Mission
  protected updateMissionPrompt(value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.mission ??= { title: block.title, prompt: '', criteria: [] };
      block.mission.prompt = value;
    });
  }

  protected updateMissionCriteria(raw: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.mission ??= { title: block.title, prompt: '', criteria: [] };
      block.mission.criteria = raw
        .split('\n')
        .map((c) => c.trim())
        .filter(Boolean);
    });
  }

  // True / False Blitz
  protected addTrueFalseItem(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.trueFalse.push({ statement: '', isTrue: true, explanation: '' });
    });
  }

  protected updateTrueFalseField(idx: number, field: 'statement' | 'explanation', value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.trueFalse[idx]) block.trueFalse[idx][field] = value;
    });
  }

  protected updateTrueFalseAnswer(idx: number, isTrue: boolean): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.trueFalse[idx]) block.trueFalse[idx].isTrue = isTrue;
    });
  }

  protected removeTrueFalseItem(idx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.trueFalse.splice(idx, 1);
    });
  }

  // Categorize / Sort
  protected updateCategorizeInstruction(value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.categorize ??= { instruction: '', categories: ['A', 'B'], items: [] };
      block.categorize.instruction = value;
    });
  }

  protected addCategoryBucket(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.categorize ??= { instruction: '', categories: ['A', 'B'], items: [] };
      if (block.categorize.categories.length < 4) {
        block.categorize.categories.push(`#${block.categorize.categories.length + 1}`);
      }
    });
  }

  protected updateCategoryBucket(idx: number, value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.categorize) block.categorize.categories[idx] = value;
    });
  }

  protected removeCategoryBucket(idx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      if (!block.categorize || block.categorize.categories.length <= 2) return;
      block.categorize.categories.splice(idx, 1);
      block.categorize.items.forEach((it) => {
        if (it.categoryIndex >= block.categorize!.categories.length) {
          it.categoryIndex = 0;
        }
      });
    });
  }

  protected categoryOptions(categories: readonly string[]): readonly UiSelectOption[] {
    return categories.map((c, i) => ({ value: String(i), label: c || `#${i + 1}` }));
  }

  protected addCategorizeItem(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.categorize ??= { instruction: '', categories: ['A', 'B'], items: [] };
      block.categorize.items.push({ text: '', categoryIndex: 0 });
    });
  }

  protected updateCategorizeItem(idx: number, text: string): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.categorize?.items[idx]) block.categorize.items[idx].text = text;
    });
  }

  protected updateCategorizeItemBucket(idx: number, bucket: string): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.categorize?.items[idx]) {
        block.categorize.items[idx].categoryIndex = Number.parseInt(bucket, 10) || 0;
      }
    });
  }

  protected removeCategorizeItem(idx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.categorize?.items.splice(idx, 1);
    });
  }

  // Listening Task
  protected updateListeningField(field: 'audioUrl' | 'transcript' | 'translation', value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.listening ??= { audioUrl: '', transcript: '', translation: '', questions: [] };
      block.listening[field] = value;
    });
  }

  protected addListeningQuestion(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.listening ??= { audioUrl: '', transcript: '', translation: '', questions: [] };
      block.listening.questions.push({ prompt: '', options: ['', '', ''], answer: 0, why: '' });
    });
  }

  protected updateListeningQuestion(qIdx: number, field: 'prompt' | 'why', value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.listening?.questions[qIdx]) block.listening.questions[qIdx][field] = value;
    });
  }

  protected updateListeningOption(qIdx: number, oIdx: number, value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.listening?.questions[qIdx]) block.listening.questions[qIdx].options[oIdx] = value;
    });
  }

  protected updateListeningAnswer(qIdx: number, value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      if (block.listening?.questions[qIdx]) {
        block.listening.questions[qIdx].answer = Number.parseInt(value, 10) || 0;
      }
    });
  }

  protected removeListeningQuestion(qIdx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.listening?.questions.splice(qIdx, 1);
    });
  }

  // Accordion
  protected addAccordionItem(): void {
    this.store.editBlock(this.block().id, (block) => {
      block.accordion.push({ title: '', body: '', icon: 'lightbulb' });
    });
  }

  protected updateAccordionField(idx: number, field: 'title' | 'body' | 'icon', value: string | null): void {
    this.store.editBlock(this.block().id, (block) => {
      if (!block.accordion[idx]) return;
      if (field === 'icon') block.accordion[idx].icon = value || null;
      else block.accordion[idx][field] = value ?? '';
    });
  }

  protected removeAccordionItem(idx: number): void {
    this.store.editBlock(this.block().id, (block) => {
      block.accordion.splice(idx, 1);
    });
  }

  // Divider
  protected updateDividerLabel(value: string): void {
    this.store.editBlock(this.block().id, (block) => {
      block.divider = { label: value };
    });
  }
}
