import { BlockEditorStore } from './block-editor.store';
import { duplicateBlock, duplicateSection, insertBlock, insertBlocks, moveBlock } from './block-document';
import { BUILT_IN_STARTER_TEMPLATES, createDefaultBlock } from './lesson-block-studio.helpers';
import { LESSON_SCHEMA_V2 } from '../../../../shared/ui/lesson-handbook/handbook.models';

const v1Seed = JSON.stringify({
  schema: 'langlab.handbook.v1',
  location: 'Madrid',
  localizations: { uk: { location: 'Мадрид' } },
  sections: [
    {
      id: 's1',
      title: 'First',
      letters: [{ letter: 'A', name: 'a', word: 'amigo', translation: 'друг', note: '' }],
      blocks: [{ id: 'intro', title: 'Original', notes: ['Text'] }],
    },
    { id: 's1', title: 'Duplicate id', blocks: [{ id: 'intro', title: 'Two', notes: [] }] },
  ],
  quiz: [{ prompt: 'Q1', options: ['A', 'B'], answer: 0, why: 'Because' }],
});

describe('BlockEditorStore (langlab.lesson.v2 Page Builder)', () => {
  it('lifts v1 documents to v2 blocks, deduplicates ids, and supports undo/redo history', () => {
    const store = new BlockEditorStore();
    store.load(v1Seed, '');
    expect(store.invalid()).toBe(false);
    expect(store.doc().schema).toBe(LESSON_SCHEMA_V2);

    // Lifted alphabet block + quiz block + deduplicated section/block ids
    const allBlocks = store.doc().sections.flatMap((s) => s.blocks);
    expect(allBlocks.some((b) => b.kind === 'alphabet')).toBe(true);
    expect(allBlocks.some((b) => b.kind === 'quiz')).toBe(true);
    const ids = store.doc().sections.flatMap((s) => [s.id, ...s.blocks.map((b) => b.id)]);
    expect(new Set(ids).size).toBe(ids.length);

    // Edit block layout/style/behavior & verify undo/redo
    const targetId = store.doc().sections[0].blocks[1].id;
    store.editBlock(targetId, (b) => {
      b.title = 'Updated Title';
      b.layout.variant = 'two-column';
      b.style.accent = 'warm';
      b.behavior.collapsible = true;
    });
    expect(store.canUndo()).toBe(true);
    expect(store.doc().sections[0].blocks[1].title).toBe('Updated Title');
    expect(store.doc().sections[0].blocks[1].layout.variant).toBe('two-column');
    expect(store.doc().sections[0].blocks[1].style.accent).toBe('warm');
    expect(store.doc().sections[0].blocks[1].behavior.collapsible).toBe(true);

    store.undo();
    expect(store.doc().sections[0].blocks[1].title).toBe('Original');
    expect(store.canRedo()).toBe(true);

    store.redo();
    expect(store.doc().sections[0].blocks[1].title).toBe('Updated Title');

    const serialized = JSON.parse(store.contentJson());
    expect(serialized.schema).toBe(LESSON_SCHEMA_V2);
    expect(serialized.localizations).toEqual({ uk: { location: 'Мадрид' } });
  });

  it('tracks selection across moves, duplicates, multi-block templates, and section copies', () => {
    const store = new BlockEditorStore();
    store.load(v1Seed, '');
    const firstBlockId = store.doc().sections[0].blocks[0].id;
    store.selectBlock(store.doc().sections[0].id, firstBlockId);

    store.edit((doc) => {
      moveBlock(doc, 0, 0, 1, 1);
      duplicateBlock(doc, 1, 1, 'Copy');
      insertBlock(doc, 1, createDefaultBlock('callout'), 0);
      insertBlocks(doc, 0, BUILT_IN_STARTER_TEMPLATES[0].createBlocks());
      duplicateSection(doc, 0, 'Section Copy');
    });

    const ids = store.doc().sections.flatMap((s) => [s.id, ...s.blocks.map((b) => b.id)]);
    expect(new Set(ids).size).toBe(ids.length);
    expect(store.selectedId()).toBe(firstBlockId);
    expect(store.selectedBlockLocation()?.block.id).toBe(firstBlockId);
  });

  it('flags malformed JSON safely without crashing and allows clean initialization', () => {
    const store = new BlockEditorStore();
    store.load('{', 'Fresh Lesson');
    expect(store.invalid()).toBe(true);
    store.edit((doc) => doc.sections.pop());
    expect(store.invalid()).toBe(true);

    store.initializeClean('Clean Start');
    expect(store.invalid()).toBe(false);
    expect(store.doc().sections.length).toBe(1);
    expect(store.doc().sections[0].title).toBe('Clean Start');
  });
});
