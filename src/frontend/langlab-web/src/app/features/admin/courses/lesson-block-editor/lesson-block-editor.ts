import { LessonCmsDetailDto, LessonEditingApiService } from '../lesson-editing-api.service';
import { LessonRevisionsApiService } from '../lesson-revisions-api.service';
import { MediaAssetDto, MediaApiService } from '../../media/media-api.service';
import { CustomBlockTemplateDto, CourseStudioApiService } from '../course-studio-api.service';
import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, CdkDropListGroup, moveItemInArray, transferArrayItem } from '@angular/cdk/drag-drop';
import { PublicationStatusValue } from '../admin-courses-api.service';
import { DatePipe } from '@angular/common';
import { extractApiError } from '../../../../core/api/api-error.model';
import { Component, computed, effect, inject, input, output, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { SessionStore } from '../../../../core/session/session.store';
import {
  HandbookBlock,
  HandbookBlockKind,
  HandbookCalloutTone,
  parseHandbookJson,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiCheckbox,
  UiField,
  UiIcon,
  UiIconName,
  UiInput,
  UiSelect,
  UiSelectOption,
  UiTextarea,
} from '../../../../shared/ui';
import { UiLessonHandbook } from '../../../../shared/ui/lesson-handbook/ui-lesson-handbook';
import {
  blockKindIcon,
  cloneHandbookEditable,
  createBlockUid,
  createDefaultAlphabetLetters,
  createDefaultBlock,
  createEmptyHandbookDocument,
  detectBlockKind,
  EditableHandbookBlock,
  EditableHandbookDocument,
  serializeEditableHandbook,
  STUDIO_BLOCK_PALETTE,
} from './lesson-block-studio.helpers';

type StudioViewMode = 'split' | 'studio' | 'preview' | 'json';
type StudioTab = 'blocks' | 'activities' | 'settings';
type PreviewDevice = 'desktop' | 'mobile';

@Component({
  selector: 'll-lesson-block-editor',
  imports: [
    CdkDrag,
    CdkDragHandle,
    CdkDropList,
    CdkDropListGroup,
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiCheckbox,
    UiField,
    UiIcon,
    UiInput,
    UiLessonHandbook,
    UiSelect,
    UiTextarea,
  ],
  templateUrl: './lesson-block-editor.html',
})
export class LessonBlockEditorComponent {
  private readonly lessonEditingApi = inject(LessonEditingApiService);
  private readonly lessonRevisionsApi = inject(LessonRevisionsApiService);
  private readonly courseStudioApi = inject(CourseStudioApiService);
  private readonly mediaApi = inject(MediaApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly session = inject(SessionStore);

  readonly lessonId = input<string>('preview-lesson');
  readonly targetLanguage = input.required<string>();
  readonly moduleTitle = input<string>('');
  readonly levelCode = input.required<string>();
  readonly embeddedMode = input<boolean>(false);
  readonly externalContentJson = input<string | null>(null);
  readonly externalTitle = input<string>('');
  readonly externalSummary = input<string>('');

  readonly saved = output<LessonCmsDetailDto>();
  readonly contentJsonChange = output<string>();

  protected readonly palette = STUDIO_BLOCK_PALETTE;
  protected readonly viewMode = signal<StudioViewMode>('split');
  protected readonly activeStudioTab = signal<StudioTab>('blocks');
  protected readonly previewDevice = signal<PreviewDevice>('desktop');

  protected readonly title = signal('');
  protected readonly summary = signal('');
  protected readonly status = signal<PublicationStatusValue>('Draft');
  protected readonly statusOptions = computed(() => (['Draft', 'Published', 'Archived'] as const)
    .map(value => ({ value, label: this.i18n.translate('admin.status' + value) })));
  protected readonly theoryText = signal('');
  protected readonly examplesText = signal('');
  protected readonly contentJson = signal('');
  protected readonly changeSummary = signal('');
  protected readonly isDemoPreview = signal(false);

  protected readonly doc = signal<EditableHandbookDocument>(cloneHandbookEditable(createEmptyHandbookDocument()));
  protected readonly activeSectionIndex = signal(0);
  protected readonly expandedBlockId = signal<string | null>(null);

  protected readonly showRevisions = signal(false);
  protected readonly showTemplatesDrawer = signal(false);
  protected readonly showAiGenerator = signal(false);
  protected readonly mediaPickerTarget = signal<{ secIdx: number; blkIdx: number } | null>(null);
  protected readonly saveTemplateModalBlock = signal<EditableHandbookBlock | null>(null);
  protected readonly newTemplateName = signal('');
  protected readonly newTemplateDesc = signal('');

  // Inline AI Lesson Generator state
  protected readonly aiSourceText = signal('');
  protected readonly aiAudience = signal('adults');
  protected readonly aiStyle = signal('practical');
  protected readonly aiUploadedFileName = signal<string | null>(null);
  protected readonly aiBusy = signal(false);

  protected readonly busy = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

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

  protected readonly detailResource = resource({
    params: () => (this.embeddedMode() ? null : this.lessonId()),
    loader: ({ params }) => (params ? firstValueFrom(this.lessonEditingApi.getLessonDetail(params)) : Promise.resolve(null)),
  });

  protected readonly revisionsResource = resource({
    params: () => (this.embeddedMode() ? null : this.lessonId()),
    loader: ({ params }) => (params ? firstValueFrom(this.lessonRevisionsApi.getLessonRevisions(params)) : Promise.resolve([])),
  });

  protected readonly templatesResource = resource({
    params: () => this.targetLanguage(),
    loader: ({ params }) => firstValueFrom(this.courseStudioApi.listBlockTemplates(params)),
  });

  protected readonly mediaResource = resource({
    params: () => (this.mediaPickerTarget() ? this.targetLanguage() : null),
    loader: ({ params }) =>
      params
        ? firstValueFrom(this.mediaApi.queryMedia({ page: 1, pageSize: 30 })).then((p) => p.items)
        : Promise.resolve([] as readonly MediaAssetDto[]),
  });

  protected readonly lessonDetail = computed(() => this.detailResource.value() ?? null);
  protected readonly revisions = computed(() => this.revisionsResource.value() ?? []);
  protected readonly savedTemplates = computed(() => this.templatesResource.value() ?? []);
  protected readonly mediaAssets = computed(() => this.mediaResource.value() ?? []);
  protected readonly parsedHandbook = computed(() => parseHandbookJson(this.contentJson()));
  protected readonly sectionDropListIds = computed(() => this.doc().sections.map((_, idx) => `studio-sec-drop-${idx}`));

  private lastHydratedExternal = '';

  constructor() {
    effect(() => {
      if (this.embeddedMode()) {
        const extJson = this.externalContentJson() ?? '';
        const key = `${this.externalTitle()}|${extJson}`;
        if (key === this.lastHydratedExternal) return;
        this.lastHydratedExternal = key;
        this.title.set(this.externalTitle());
        this.summary.set(this.externalSummary());
        this.hydrateFromJson(extJson, this.externalTitle());
        return;
      }

      const detail = this.detailResource.value();
      if (!detail) return;
      this.status.set(detail.status);
      this.title.set(detail.title);
      this.summary.set(detail.summary);
      this.theoryText.set(detail.theoryText);
      this.examplesText.set(detail.examplesText);
      this.isDemoPreview.set(detail.isDemoPreview);
      this.changeSummary.set('');
      this.hydrateFromJson(detail.contentJson ?? '', detail.title);
    });
  }

  private hydrateFromJson(rawJson: string, fallbackTitle: string): void {
    const parsed = parseHandbookJson(rawJson);
    const editable = cloneHandbookEditable(parsed ?? createEmptyHandbookDocument(fallbackTitle));
    this.doc.set(editable);
    this.contentJson.set(rawJson.trim() ? rawJson : serializeEditableHandbook(editable));
    this.activeSectionIndex.set(0);
    const firstBlock = editable.sections[0]?.blocks[0];
    this.expandedBlockId.set(firstBlock?.id ?? null);
  }

  private commitDoc(mutator: (draft: EditableHandbookDocument) => void): void {
    const next = cloneHandbookEditable(parseHandbookJson(serializeEditableHandbook(this.doc())) ?? createEmptyHandbookDocument(this.title()));
    mutator(next);
    this.doc.set(next);
    const serialized = serializeEditableHandbook(next);
    this.contentJson.set(serialized);
    if (this.embeddedMode()) {
      this.lastHydratedExternal = `${this.title()}|${serialized}`;
      this.contentJsonChange.emit(serialized);
    }
  }

  protected onRawJsonEdited(raw: string): void {
    this.contentJson.set(raw);
    const parsed = parseHandbookJson(raw);
    if (parsed) {
      this.doc.set(cloneHandbookEditable(parsed));
      if (this.embeddedMode()) {
        this.lastHydratedExternal = `${this.title()}|${raw}`;
        this.contentJsonChange.emit(raw);
      }
    }
  }

  protected iconForKind(kind: HandbookBlockKind): UiIconName {
    return blockKindIcon(kind);
  }

  protected reviewTone(status: string): 'success' | 'warning' | 'danger' | 'neutral' {
    switch (status) {
      case 'Approved':
        return 'success';
      case 'InReview':
        return 'warning';
      case 'Rejected':
        return 'danger';
      default:
        return 'neutral';
    }
  }

  // --- Section operations ---
  protected addSection(): void {
    this.commitDoc((d) => {
      const n = d.sections.length + 1;
      const blk = cloneHandbookEditable({
        ...createEmptyHandbookDocument(),
        sections: [{ id: `sec-${n}`, label: `0${n}`, title: this.i18n.translate('editor.sectionName', { index: n }), description: '', blocks: [createDefaultBlock('theory')] }],
      }).sections[0];
      d.sections.push(blk);
      this.activeSectionIndex.set(d.sections.length - 1);
      this.expandedBlockId.set(blk.blocks[0]?.id ?? null);
    });
  }

  protected removeSection(secIdx: number): void {
    if (this.doc().sections.length <= 1) return;
    this.commitDoc((d) => {
      d.sections.splice(secIdx, 1);
    });
    this.activeSectionIndex.set(Math.max(0, Math.min(this.activeSectionIndex(), this.doc().sections.length - 1)));
  }

  protected onDropSection(event: CdkDragDrop<unknown>): void {
    if (event.previousIndex === event.currentIndex) return;
    this.commitDoc((d) => {
      moveItemInArray(d.sections, event.previousIndex, event.currentIndex);
    });
  }

  protected updateSectionField(secIdx: number, field: 'label' | 'title' | 'description', value: string): void {
    this.commitDoc((d) => {
      if (d.sections[secIdx]) {
        d.sections[secIdx][field] = value;
      }
    });
  }

  // --- Palette & Drag-and-Drop Block operations ---
  protected insertBlockFromPalette(kind: HandbookBlockKind, targetSecIdx?: number, insertIndex?: number): void {
    const secIdx = targetSecIdx ?? Math.min(this.activeSectionIndex(), Math.max(0, this.doc().sections.length - 1));
    let createdId: string | null = null;
    this.commitDoc((d) => {
      if (d.sections.length === 0) {
        d.sections.push({
          id: 'sec-1',
          label: '01',
          title: this.title() || this.i18n.translate('editor.sectionName', { index: 1 }),
          description: '',
          blocks: [],
          letters: [],
        });
      }
      const sec = d.sections[secIdx] ?? d.sections[0];
      if (kind === 'alphabet') {
        if (sec.letters.length === 0) {
          sec.letters = createDefaultAlphabetLetters().map((l) => ({ ...l }));
        }
      }
      const rawBlock = createDefaultBlock(kind);
      const editableBlock = cloneHandbookEditable({
        ...createEmptyHandbookDocument(),
        sections: [{ id: 'tmp', label: '01', title: 'tmp', description: '', blocks: [rawBlock] }],
      }).sections[0].blocks[0];
      createdId = editableBlock.id;
      if (insertIndex !== undefined && insertIndex >= 0 && insertIndex <= sec.blocks.length) {
        sec.blocks.splice(insertIndex, 0, editableBlock);
      } else {
        sec.blocks.push(editableBlock);
      }
    });
    if (createdId) {
      this.expandedBlockId.set(createdId);
      this.activeStudioTab.set('blocks');
    }
  }

  protected insertFromCustomTemplate(tpl: CustomBlockTemplateDto): void {
    try {
      const parsed = JSON.parse(tpl.blockJson) as HandbookBlock;
      const secIdx = Math.min(this.activeSectionIndex(), Math.max(0, this.doc().sections.length - 1));
      let createdId: string | null = null;
      this.commitDoc((d) => {
        const sec = d.sections[secIdx] ?? d.sections[0];
        if (!sec) return;
        const fresh: HandbookBlock = { ...parsed, id: createBlockUid(), kind: detectBlockKind(parsed) };
        const editableBlock = cloneHandbookEditable({
          ...createEmptyHandbookDocument(),
          sections: [{ id: 'tmp', label: '01', title: 'tmp', description: '', blocks: [fresh] }],
        }).sections[0].blocks[0];
        createdId = editableBlock.id;
        sec.blocks.push(editableBlock);
      });
      if (createdId) {
        this.expandedBlockId.set(createdId);
        this.showTemplatesDrawer.set(false);
        this.feedbackTone.set('success');
        this.feedback.set(this.i18n.translate('editor.inserted', { name: tpl.name }));
      }
    } catch {
      this.feedbackTone.set('error');
      this.feedback.set(this.i18n.translate('editor.json'));
    }
  }

  protected onDropBlock(secIdx: number, event: CdkDragDrop<EditableHandbookBlock[]>): void {
    // Dropped directly from the Block Palette!
    if (event.previousContainer.id === 'studio-palette-list') {
      const kind = event.item.data as HandbookBlockKind | undefined;
      if (kind) {
        this.insertBlockFromPalette(kind, secIdx, event.currentIndex);
      }
      return;
    }

    const fromSecMatch = /^studio-sec-drop-(\d+)$/.exec(event.previousContainer.id);
    if (!fromSecMatch) return;
    const fromSecIdx = Number.parseInt(fromSecMatch[1], 10);

    this.commitDoc((d) => {
      if (fromSecIdx === secIdx) {
        moveItemInArray(d.sections[secIdx].blocks, event.previousIndex, event.currentIndex);
      } else {
        transferArrayItem(
          d.sections[fromSecIdx].blocks,
          d.sections[secIdx].blocks,
          event.previousIndex,
          event.currentIndex,
        );
      }
    });
  }

  protected moveBlock(secIdx: number, blkIdx: number, dir: -1 | 1): void {
    const target = blkIdx + dir;
    const blocks = this.doc().sections[secIdx]?.blocks ?? [];
    if (target < 0 || target >= blocks.length) return;
    this.commitDoc((d) => {
      moveItemInArray(d.sections[secIdx].blocks, blkIdx, target);
    });
  }

  protected duplicateBlock(secIdx: number, blkIdx: number): void {
    let dupId: string | null = null;
    this.commitDoc((d) => {
      const src = d.sections[secIdx]?.blocks[blkIdx];
      if (!src) return;
      const copy = structuredClone(src);
      copy.id = createBlockUid();
      copy.title = this.i18n.translate('editor.copy', { title: copy.title });
      dupId = copy.id;
      d.sections[secIdx].blocks.splice(blkIdx + 1, 0, copy);
    });
    if (dupId) this.expandedBlockId.set(dupId);
  }

  protected removeBlock(secIdx: number, blkIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx]?.blocks.splice(blkIdx, 1);
    });
  }

  protected toggleBlockExpanded(blockId: string): void {
    this.expandedBlockId.update((curr) => (curr === blockId ? null : blockId));
  }

  // --- Block Field Editors ---
  protected updateBlockTitle(secIdx: number, blkIdx: number, value: string): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].title = value;
    });
  }

  protected addBlockNote(secIdx: number, blkIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].notes.push('');
    });
  }

  protected updateBlockNote(secIdx: number, blkIdx: number, noteIdx: number, value: string): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].notes[noteIdx] = value;
    });
  }

  protected removeBlockNote(secIdx: number, blkIdx: number, noteIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].notes.splice(noteIdx, 1);
    });
  }

  // Vocabulary / Examples
  protected addExample(secIdx: number, blkIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].examples.push({ target: '', translation: '', phonetics: '', ipa: '' });
    });
  }

  protected updateExample(
    secIdx: number,
    blkIdx: number,
    exIdx: number,
    field: 'target' | 'translation' | 'phonetics' | 'ipa',
    value: string,
  ): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].examples[exIdx][field] = value;
    });
  }

  protected removeExample(secIdx: number, blkIdx: number, exIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].examples.splice(exIdx, 1);
    });
  }

  // Dialogue
  protected addDialogueLine(secIdx: number, blkIdx: number): void {
    this.commitDoc((d) => {
      const list = d.sections[secIdx].blocks[blkIdx].dialogue;
      const speaker = list.length % 2 === 0 ? 'Ana' : 'Carlos';
      list.push({ speaker, target: '', translation: '', note: '' });
    });
  }

  protected updateDialogueLine(
    secIdx: number,
    blkIdx: number,
    dIdx: number,
    field: 'speaker' | 'target' | 'translation' | 'note',
    value: string,
  ): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].dialogue[dIdx][field] = value;
    });
  }

  protected removeDialogueLine(secIdx: number, blkIdx: number, dIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].dialogue.splice(dIdx, 1);
    });
  }

  // Callout
  protected ensureCallout(secIdx: number, blkIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].callout ??= { tone: 'tip', title: this.i18n.translate('editor.hint'), body: '' };
    });
  }

  protected updateCallout(secIdx: number, blkIdx: number, field: 'tone' | 'title' | 'body', value: string): void {
    this.commitDoc((d) => {
      const blk = d.sections[secIdx].blocks[blkIdx];
      blk.callout ??= { tone: 'tip', title: '', body: '' };
      if (field === 'tone') {
        blk.callout = { ...blk.callout, tone: value as HandbookCalloutTone };
      } else {
        blk.callout = { ...blk.callout, [field]: value };
      }
    });
  }

  protected removeCallout(secIdx: number, blkIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].callout = null;
    });
  }

  // Media
  protected ensureMedia(secIdx: number, blkIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].media ??= { mediaKind: 'image', url: '', caption: '', altText: '' };
    });
  }

  protected updateMedia(
    secIdx: number,
    blkIdx: number,
    field: 'mediaKind' | 'url' | 'caption' | 'altText',
    value: string,
  ): void {
    this.commitDoc((d) => {
      const blk = d.sections[secIdx].blocks[blkIdx];
      blk.media ??= { mediaKind: 'image', url: '', caption: '', altText: '' };
      if (field === 'mediaKind') {
        blk.media = { ...blk.media, mediaKind: value as 'image' | 'audio' | 'video' };
      } else {
        blk.media = { ...blk.media, [field]: value };
      }
    });
  }

  protected pickMediaAsset(asset: MediaAssetDto): void {
    const target = this.mediaPickerTarget();
    if (!target) return;
    const mediaKind: 'image' | 'audio' | 'video' = asset.kind === 'Audio' ? 'audio' : 'image';
    this.commitDoc((d) => {
      d.sections[target.secIdx].blocks[target.blkIdx].media = {
        mediaKind,
        url: asset.publicUrl,
        caption: asset.altText || asset.fileName,
        altText: asset.altText || asset.fileName,
      };
    });
    this.mediaPickerTarget.set(null);
  }

  // Tables
  protected addTable(secIdx: number, blkIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].tables.push({
        headers: [this.i18n.translate('editor.columnName', { index: "1" }), this.i18n.translate('editor.columnName', { index: "2" })],
        rows: [[this.i18n.translate('editor.cell', { index: "1" }), this.i18n.translate('editor.cell', { index: "2" })]],
      });
    });
  }

  protected updateTableHeader(secIdx: number, blkIdx: number, tIdx: number, hIdx: number, value: string): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].tables[tIdx].headers[hIdx] = value;
    });
  }

  protected updateTableCell(secIdx: number, blkIdx: number, tIdx: number, rIdx: number, cIdx: number, value: string): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].tables[tIdx].rows[rIdx][cIdx] = value;
    });
  }

  protected addTableRow(secIdx: number, blkIdx: number, tIdx: number): void {
    this.commitDoc((d) => {
      const tbl = d.sections[secIdx].blocks[blkIdx].tables[tIdx];
      tbl.rows.push(tbl.headers.map(() => ''));
    });
  }

  protected addTableColumn(secIdx: number, blkIdx: number, tIdx: number): void {
    this.commitDoc((d) => {
      const tbl = d.sections[secIdx].blocks[blkIdx].tables[tIdx];
      tbl.headers.push(this.i18n.translate('editor.columnName', { index: tbl.headers.length + 1 }));
      tbl.rows.forEach((r) => r.push(''));
    });
  }

  protected removeTableRow(secIdx: number, blkIdx: number, tIdx: number, rIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].blocks[blkIdx].tables[tIdx].rows.splice(rIdx, 1);
    });
  }

  // Alphabet letters on Section
  protected addAlphabetLetter(secIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].letters.push({ letter: '', name: '', word: '', translation: '', note: '' });
    });
  }

  protected updateAlphabetLetter(
    secIdx: number,
    lIdx: number,
    field: 'letter' | 'name' | 'word' | 'translation' | 'note',
    value: string,
  ): void {
    this.commitDoc((d) => {
      d.sections[secIdx].letters[lIdx][field] = value;
    });
  }

  protected removeAlphabetLetter(secIdx: number, lIdx: number): void {
    this.commitDoc((d) => {
      d.sections[secIdx].letters.splice(lIdx, 1);
    });
  }

  // --- Activities: Practice, Quiz, Review Lists, Mission ---
  protected updatePracticeWordsCsv(csv: string): void {
    this.commitDoc((d) => {
      d.practice.words = csv
        .split(',')
        .map((w) => w.trim())
        .filter((w) => w.length > 0);
    });
  }

  protected addGapExercise(): void {
    this.commitDoc((d) => {
      d.practice.gaps.push({ prompt: this.i18n.translate('editor.gap'), solution: '' });
    });
  }

  protected updateGapExercise(idx: number, field: 'prompt' | 'solution', value: string): void {
    this.commitDoc((d) => {
      d.practice.gaps[idx][field] = value;
    });
  }

  protected removeGapExercise(idx: number): void {
    this.commitDoc((d) => {
      d.practice.gaps.splice(idx, 1);
    });
  }

  protected addTranslationExercise(): void {
    this.commitDoc((d) => {
      d.practice.translations.push({ prompt: '', solution: '' });
    });
  }

  protected updateTranslationExercise(idx: number, field: 'prompt' | 'solution', value: string): void {
    this.commitDoc((d) => {
      d.practice.translations[idx][field] = value;
    });
  }

  protected removeTranslationExercise(idx: number): void {
    this.commitDoc((d) => {
      d.practice.translations.splice(idx, 1);
    });
  }

  protected addQuizQuestion(): void {
    this.commitDoc((d) => {
      d.quiz.push({ prompt: '', options: [this.i18n.translate('editor.option', { index: "A" }), this.i18n.translate('editor.option', { index: "B" }), this.i18n.translate('editor.option', { index: "C" })], answer: 0, why: '' });
    });
  }

  protected updateQuizQuestion(idx: number, field: 'prompt' | 'why', value: string): void {
    this.commitDoc((d) => {
      d.quiz[idx][field] = value;
    });
  }

  protected updateQuizOption(qIdx: number, oIdx: number, value: string): void {
    this.commitDoc((d) => {
      d.quiz[qIdx].options[oIdx] = value;
    });
  }

  protected updateQuizAnswer(qIdx: number, value: string): void {
    const parsed = Number.parseInt(value, 10);
    if (!Number.isFinite(parsed)) return;
    this.commitDoc((d) => {
      d.quiz[qIdx].answer = parsed;
    });
  }

  protected quizAnswerOptions(options: readonly string[]): readonly UiSelectOption[] {
    return options.map((opt, idx) => ({ value: String(idx), label: `#${idx + 1}: ${opt || '...'}` }));
  }

  protected removeQuizQuestion(idx: number): void {
    this.commitDoc((d) => {
      d.quiz.splice(idx, 1);
    });
  }

  // Mission & Settings
  protected updateDocMeta(field: 'location' | 'estimatedMinutes' | 'xpReward', value: string): void {
    this.commitDoc((d) => {
      if (field === 'location') d.location = value;
      else if (field === 'estimatedMinutes') d.estimatedMinutes = Number.parseInt(value, 10) || 15;
      else d.xpReward = Number.parseInt(value, 10) || 60;
    });
  }

  protected addObjective(): void {
    this.commitDoc((d) => {
      d.objectives.push('');
    });
  }

  protected updateObjective(idx: number, value: string): void {
    this.commitDoc((d) => {
      d.objectives[idx] = value;
    });
  }

  protected removeObjective(idx: number): void {
    this.commitDoc((d) => {
      d.objectives.splice(idx, 1);
    });
  }

  protected updateMission(field: 'title' | 'prompt', value: string): void {
    this.commitDoc((d) => {
      d.mission = { ...d.mission, [field]: value };
    });
  }

  protected updateMissionCriteriaLines(text: string): void {
    this.commitDoc((d) => {
      d.mission = {
        ...d.mission,
        criteria: text
          .split('\n')
          .map((l) => l.trim())
          .filter((l) => l.length > 0),
      };
    });
  }

  // --- Save Custom Block Template ---
  protected openSaveTemplate(blk: EditableHandbookBlock): void {
    this.saveTemplateModalBlock.set(blk);
    this.newTemplateName.set(blk.title || this.i18n.translate('editor.custom'));
    this.newTemplateDesc.set('');
  }

  protected async confirmSaveTemplate(): Promise<void> {
    const blk = this.saveTemplateModalBlock();
    if (!blk || !this.newTemplateName().trim()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(
        this.courseStudioApi.createBlockTemplate({
          name: this.newTemplateName().trim(),
          description: this.newTemplateDesc().trim() || null,
          category: blk.kind,
          iconName: this.iconForKind(blk.kind),
          targetLanguage: this.targetLanguage(),
          blockJson: JSON.stringify(blk),
        }),
      );
      this.saveTemplateModalBlock.set(null);
      this.templatesResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('editor.savedTemplate'));
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async deleteCustomTemplate(id: string): Promise<void> {
    try {
      await firstValueFrom(this.courseStudioApi.deleteBlockTemplate(id));
      this.templatesResource.reload();
    } catch (err: unknown) {
      this.handleError(err);
    }
  }

  // --- Inline AI Lesson Generation from File/Notes ---
  protected async onAiFileSelected(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;
    this.aiBusy.set(true);
    this.feedback.set(null);
    try {
      const extracted = await firstValueFrom(this.courseStudioApi.extractStudioSource(file));
      this.aiUploadedFileName.set(`${extracted.fileName} (${extracted.unitCount} ${extracted.unitLabel})`);
      this.aiSourceText.set(extracted.extractedText);
      this.feedbackTone.set('info');
      this.feedback.set(this.i18n.translate('editor.extracted', { count: extracted.characterCount, name: extracted.fileName }));
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.aiBusy.set(false);
      input.value = '';
    }
  }

  protected async generateBlocksWithAi(): Promise<void> {
    if (!this.aiSourceText().trim()) return;
    this.aiBusy.set(true);
    this.feedback.set(null);
    try {
      const res = await firstValueFrom(
        this.courseStudioApi.generateLessonBlocks({
          topicOrTitle: this.title().trim() || this.i18n.translate('editor.lesson'),
          sourceText: this.aiSourceText().trim(),
          targetLanguage: this.targetLanguage(),
          instructionLocale: this.i18n.locale(),
          levelCode: this.levelCode(),
          targetAudience: this.aiAudience(),
          pedagogicalStyle: this.aiStyle(),
          existingHandbookJson: this.contentJson().trim() || null,
        }),
      );
      if (!this.title().trim()) this.title.set(res.title);
      if (!this.summary().trim()) this.summary.set(res.summary);
      this.theoryText.set(res.theoryText);
      this.examplesText.set(res.examplesText);
      this.hydrateFromJson(res.contentJson, res.title);
      if (this.embeddedMode()) {
        this.contentJsonChange.emit(this.contentJson());
      }
      this.showAiGenerator.set(false);
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('editor.generated', { model: res.modelName }));
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.aiBusy.set(false);
    }
  }

  // --- Save & Workflow ---
  protected async saveBlocks(): Promise<void> {
    if (this.embeddedMode()) return;
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const serialized = this.viewMode() === 'json' ? this.contentJson().trim() : serializeEditableHandbook(this.doc());
      this.contentJson.set(serialized);
      const updated = await firstValueFrom(
        this.lessonEditingApi.saveLessonBlocks(this.lessonId(), {
          title: this.title().trim() || null,
          summary: this.summary().trim() || null,
          theoryText: this.theoryText(),
          examplesText: this.examplesText(),
          contentJson: serialized || null,
          changeSummary: this.changeSummary().trim() || 'Updated via Visual CMS Block Studio',
          isDemoPreview: this.isDemoPreview(),
          status: this.status(),
          expectedVersion: this.lessonDetail()?.version,
        }),
      );
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('editor.saved'));
      this.detailResource.reload();
      this.revisionsResource.reload();
      this.saved.emit(updated);
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async restoreRevision(revisionId: string): Promise<void> {
    this.busy.set(true);
    try {
      const updated = await firstValueFrom(this.lessonRevisionsApi.restoreLessonRevision(this.lessonId(), revisionId));
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('editor.restored'));
      this.detailResource.reload();
      this.revisionsResource.reload();
      this.saved.emit(updated);
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async submitForReview(): Promise<void> {
    await this.runWorkflowAction(
      () => this.lessonRevisionsApi.submitLessonForReview(this.lessonId()),
      this.i18n.translate('editor.review'),
    );
  }

  protected async approveReview(): Promise<void> {
    await this.runWorkflowAction(() => this.lessonRevisionsApi.approveLessonReview(this.lessonId(), null), this.i18n.translate('editor.approved'));
  }

  protected async rejectReview(): Promise<void> {
    await this.runWorkflowAction(
      () => this.lessonRevisionsApi.rejectLessonReview(this.lessonId(), this.i18n.translate('editor.revisionReason')),
      this.i18n.translate('editor.rejected'),
    );
  }

  protected async publishCms(): Promise<void> {
    await this.runWorkflowAction(
      () => this.lessonRevisionsApi.publishLessonCms(this.lessonId()),
      this.i18n.translate('editor.publishedNotice'),
    );
  }

  private async runWorkflowAction(call: () => ReturnType<LessonRevisionsApiService['publishLessonCms']>, msg: string): Promise<void> {
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const updated = await firstValueFrom(call());
      this.feedbackTone.set('success');
      this.feedback.set(msg);
      this.detailResource.reload();
      this.revisionsResource.reload();
      this.saved.emit(updated);
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.busy.set(false);
    }
  }

  private handleError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedback.set(extractApiError(err, this.i18n.translate('editor.error')));
  }
}
