import { computed, Injectable, signal } from '@angular/core';
import { readDocument, writeDocument } from './block-document';
import {
  cloneHandbookEditable,
  createEmptyHandbookDocument,
  type EditableHandbookBlock,
  type EditableHandbookDocument,
  type EditableHandbookSection,
} from './lesson-block-studio.helpers';

export type BlockPartKind =
  | 'notes'
  | 'media'
  | 'callout'
  | 'dialogue'
  | 'tables'
  | 'examples'
  | 'letters';

export interface MediaPickerRequest {
  readonly target: string;
  readonly tab: 'library' | 'upload';
  readonly imageOnly: boolean;
}

export type BuilderSelection =
  | { readonly kind: 'header' }
  | { readonly kind: 'section'; readonly sectionId: string }
  | {
      readonly kind: 'block';
      readonly sectionId: string;
      readonly blockId: string;
      readonly part?: BlockPartKind | null;
    };

export type BuilderViewport = 'desktop' | 'tablet' | 'mobile';
export type BuilderLeftTab = 'components' | 'templates' | 'outline';
export type BuilderInspectorTab = 'content' | 'layout' | 'style' | 'behavior';

export interface QuickInsertAnchor {
  readonly sectionIndex: number;
  readonly blockIndex: number;
}

const MAX_HISTORY = 50;

@Injectable()
export class BlockEditorStore {
  private original = '';
  private readonly past = signal<EditableHandbookDocument[]>([]);
  private readonly future = signal<EditableHandbookDocument[]>([]);

  readonly showAiGenerator = signal(false);
  readonly saveTemplateModalBlock = signal<EditableHandbookBlock | null>(null);
  readonly feedback = signal<string | null>(null);
  readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  readonly title = signal('');
  readonly summary = signal('');

  readonly viewport = signal<BuilderViewport>('desktop');
  readonly leftPanelOpen = signal(true);
  readonly rightPanelOpen = signal(true);
  readonly focusFullscreen = signal(false);
  readonly leftTab = signal<BuilderLeftTab>('components');
  readonly inspectorTab = signal<BuilderInspectorTab>('content');
  readonly isDraggingFromLibrary = signal(false);
  readonly quickInsertAnchor = signal<QuickInsertAnchor | null>(null);
  readonly mediaPickerTarget = signal<MediaPickerRequest | null>(null);

  private readonly tree = signal(cloneHandbookEditable(createEmptyHandbookDocument()));
  readonly doc = this.tree.asReadonly();
  readonly selection = signal<BuilderSelection>({ kind: 'header' });
  readonly activeSectionIndex = signal(0);
  readonly contentJson = signal('');
  readonly invalid = signal(false);

  readonly canUndo = computed(() => this.past().length > 0);
  readonly canRedo = computed(() => this.future().length > 0);
  readonly isDirty = computed(() => this.contentJson() !== this.original);

  readonly selectedId = computed<string | null>(() => {
    const sel = this.selection();
    return sel.kind === 'block' ? sel.blockId : null;
  });

  readonly selectedPart = computed<BlockPartKind | null>(() => {
    const sel = this.selection();
    return sel.kind === 'block' ? (sel.part ?? null) : null;
  });

  readonly selectedBlockLocation = computed<{
    sectionIndex: number;
    blockIndex: number;
    section: EditableHandbookSection;
    block: EditableHandbookBlock;
  } | null>(() => {
    const sel = this.selection();
    if (sel.kind !== 'block') return null;
    const sections = this.doc().sections;
    for (let sIdx = 0; sIdx < sections.length; sIdx++) {
      const bIdx = sections[sIdx].blocks.findIndex((b) => b.id === sel.blockId);
      if (bIdx >= 0) {
        return {
          sectionIndex: sIdx,
          blockIndex: bIdx,
          section: sections[sIdx],
          block: sections[sIdx].blocks[bIdx],
        };
      }
    }
    return null;
  });

  readonly selectedSectionLocation = computed<{
    sectionIndex: number;
    section: EditableHandbookSection;
  } | null>(() => {
    const sel = this.selection();
    if (sel.kind !== 'section') return null;
    const sections = this.doc().sections;
    const idx = sections.findIndex((s) => s.id === sel.sectionId);
    return idx >= 0 ? { sectionIndex: idx, section: sections[idx] } : null;
  });

  readonly sectionDropListIds = computed(() =>
    this.doc().sections.map((s) => 'studio-sec-drop-' + s.id),
  );

  onChange?: (raw: string) => void;

  load(raw: string, title: string) {
    const data = readDocument(raw, title);
    this.invalid.set(!data);
    const next = data ?? cloneHandbookEditable(createEmptyHandbookDocument(title));
    this.tree.set(next);
    this.original = raw.trim() ? raw : writeDocument(next);
    this.contentJson.set(this.original);
    this.past.set([]);
    this.future.set([]);
    this.activeSectionIndex.set(0);
    this.mediaPickerTarget.set(null);
    this.quickInsertAnchor.set(null);
    const firstSec = next.sections[0];
    const firstBlk = firstSec?.blocks[0];
    if (firstSec && firstBlk) {
      this.selection.set({ kind: 'block', sectionId: firstSec.id, blockId: firstBlk.id });
    } else {
      this.selection.set({ kind: 'header' });
    }
  }

  initializeClean(title: string) {
    const fresh = cloneHandbookEditable(createEmptyHandbookDocument(title));
    this.invalid.set(false);
    this.commit(fresh, true);
    const firstSec = fresh.sections[0];
    const firstBlk = firstSec?.blocks[0];
    if (firstSec && firstBlk) {
      this.selection.set({ kind: 'block', sectionId: firstSec.id, blockId: firstBlk.id });
    }
  }

  replaceFromJson(raw: string, title: string): boolean {
    const data = readDocument(raw, title);
    if (!data) return false;
    this.invalid.set(false);
    this.commit(data, true);
    const firstSec = data.sections[0];
    const firstBlk = firstSec?.blocks[0];
    if (firstSec && firstBlk) {
      this.selection.set({ kind: 'block', sectionId: firstSec.id, blockId: firstBlk.id });
    } else {
      this.selection.set({ kind: 'header' });
    }
    return true;
  }

  reset() {
    this.load(this.original, this.title());
    this.onChange?.(this.original);
  }

  markSaved(raw: string) {
    this.original = raw;
  }

  selectHeader() {
    this.selection.set({ kind: 'header' });
    this.quickInsertAnchor.set(null);
    this.rightPanelOpen.set(true);
  }

  selectSection(sectionId: string) {
    const idx = this.doc().sections.findIndex((s) => s.id === sectionId);
    if (idx >= 0) this.activeSectionIndex.set(idx);
    this.selection.set({ kind: 'section', sectionId });
    this.quickInsertAnchor.set(null);
    this.rightPanelOpen.set(true);
  }

  selectBlock(sectionId: string, blockId: string, part: BlockPartKind | null = null) {
    const idx = this.doc().sections.findIndex((s) => s.id === sectionId);
    if (idx >= 0) this.activeSectionIndex.set(idx);
    this.selection.set({ kind: 'block', sectionId, blockId, part });
    this.quickInsertAnchor.set(null);
    this.rightPanelOpen.set(true);
  }

  selectBlockPart(part: BlockPartKind | null) {
    const sel = this.selection();
    if (sel.kind !== 'block') return;
    this.selection.set({ ...sel, part });
    this.rightPanelOpen.set(true);
  }

  openMediaPicker(target: string, tab: 'library' | 'upload' = 'library', imageOnly = target === '__hero__') {
    this.mediaPickerTarget.set({ target, tab, imageOnly });
  }

  selectBlockById(blockId: string) {
    const sections = this.doc().sections;
    for (let i = 0; i < sections.length; i++) {
      if (sections[i].blocks.some((b) => b.id === blockId)) {
        this.activeSectionIndex.set(i);
        this.selection.set({ kind: 'block', sectionId: sections[i].id, blockId });
        this.rightPanelOpen.set(true);
        return;
      }
    }
  }

  undo() {
    const stack = this.past();
    if (stack.length === 0) return;
    const prev = stack[stack.length - 1];
    this.past.set(stack.slice(0, -1));
    this.future.update((f) => [structuredClone(this.tree()), ...f].slice(0, MAX_HISTORY));
    this.applySnapshot(prev);
  }

  redo() {
    const stack = this.future();
    if (stack.length === 0) return;
    const next = stack[0];
    this.future.set(stack.slice(1));
    this.past.update((p) => [...p, structuredClone(this.tree())].slice(-MAX_HISTORY));
    this.applySnapshot(next);
  }

  editBlock(id: string, update: (block: EditableHandbookBlock) => void) {
    if (this.invalid()) return;
    const doc = this.doc();
    for (const section of doc.sections) {
      const index = section.blocks.findIndex((block) => block.id === id);
      if (index < 0) continue;
      const blocks = [...section.blocks];
      const block = structuredClone(blocks[index]);
      update(block);
      blocks[index] = block;
      this.commit({
        ...doc,
        sections: doc.sections.map((item) => (item === section ? { ...section, blocks } : item)),
      });
      return;
    }
  }

  editSection(sectionId: string, update: (section: EditableHandbookSection) => void) {
    if (this.invalid()) return;
    const doc = this.doc();
    const index = doc.sections.findIndex((s) => s.id === sectionId);
    if (index < 0) return;
    const section = structuredClone(doc.sections[index]);
    update(section);
    const sections = [...doc.sections];
    sections[index] = section;
    this.commit({ ...doc, sections });
  }

  edit(update: (doc: EditableHandbookDocument) => void) {
    if (this.invalid()) return;
    const draft = structuredClone(this.doc());
    update(draft);
    this.commit(draft);
  }

  private commit(draft: EditableHandbookDocument, recordHistory = true) {
    if (recordHistory) {
      this.past.update((p) => [...p, structuredClone(this.tree())].slice(-MAX_HISTORY));
      this.future.set([]);
    }
    this.applySnapshot(draft);
  }

  private applySnapshot(snapshot: EditableHandbookDocument) {
    this.tree.set(snapshot);
    const json = writeDocument(snapshot);
    this.contentJson.set(json);
    this.onChange?.(json);
  }
}
