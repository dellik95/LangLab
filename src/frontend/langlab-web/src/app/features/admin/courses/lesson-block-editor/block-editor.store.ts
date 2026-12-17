import { computed, Injectable, signal } from '@angular/core';
import { readDocument, writeDocument } from './block-document';
import {
  cloneHandbookEditable,
  createEmptyHandbookDocument,
  type EditableHandbookBlock,
  type EditableHandbookDocument,
} from './lesson-block-studio.helpers';

@Injectable()
export class BlockEditorStore {
  private original = '';
  readonly showTemplatesDrawer = signal(false);
  readonly showAiGenerator = signal(false);
  readonly saveTemplateModalBlock = signal<EditableHandbookBlock | null>(null);
  readonly feedback = signal<string | null>(null);
  readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  readonly title = signal('');
  readonly summary = signal('');
  readonly theoryText = signal('');
  readonly examplesText = signal('');

  private readonly tree = signal(cloneHandbookEditable(createEmptyHandbookDocument()));
  readonly doc = this.tree.asReadonly();
  readonly selectedId = signal<string | null>(null);
  readonly activeSectionIndex = signal(0);
  readonly mediaPickerTarget = signal<string | null>(null);
  readonly contentJson = signal('');
  readonly invalid = signal(false);
  readonly sectionDropListIds = computed(() =>
    this.doc().sections.map((s) => 'studio-sec-drop-' + s.id),
  );
  onChange?: (raw: string) => void;

  load(raw: string, title: string) {
    const data = readDocument(raw, title);
    this.invalid.set(!data);
    this.tree.set(data ?? cloneHandbookEditable(createEmptyHandbookDocument()));
    this.original = raw.trim() ? raw : writeDocument(this.doc());
    this.contentJson.set(this.original);
    this.activeSectionIndex.set(0);
    this.mediaPickerTarget.set(null);
    this.selectedId.set(data?.sections[0]?.blocks[0]?.id ?? null);
  }

  reset() {
    this.load(this.original, '');
    this.onChange?.(this.original);
  }

  raw(raw: string) {
    this.contentJson.set(raw);
    const data = raw.trim() ? readDocument(raw, '') : null;
    this.invalid.set(!data);
    if (data) {
      this.tree.set(data);
      this.onChange?.(raw);
    }
  }

  markSaved(raw: string) {
    this.original = raw;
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

  edit(update: (doc: EditableHandbookDocument) => void) {
    if (this.invalid()) return;
    const draft = structuredClone(this.doc());
    update(draft);
    this.commit(draft);
  }

  private commit(draft: EditableHandbookDocument) {
    this.tree.set(draft);
    const json = writeDocument(draft);
    this.contentJson.set(json);
    this.onChange?.(json);
  }
}
