import { BlockEditorStore } from './block-editor.store';
import { duplicateBlock, insertBlock, moveBlock } from './block-document';

const extension = { id: 'foreign', kind: 'interactive-map', title: 'Map', coordinates: [1, 2] };
const legacy = JSON.stringify({
  schema: 'legacy',
  vendor: { data: 1 },
  localizations: { uk: { location: 'Місто' } },
  sections: [
    {
      id: 's',
      title: 'First',
      blocks: [{ id: 'intro', title: 'Original', notes: ['Text'] }, extension],
    },
    { id: 's', blocks: [{ id: 'intro', title: 'Two', notes: [] }] },
  ],
});

describe('BlockEditorStore', () => {
  it('preserves older documents, extensions, translations and incomplete input on consecutive edits', () => {
    const store = new BlockEditorStore();
    store.load(legacy, '');
    expect(store.contentJson()).toBe(legacy);
    store.edit((doc) => doc.sections[0].blocks[0].notes.push(''));
    store.edit((doc) => (doc.sections[0].blocks[0].title = 'New'));
    expect(store.doc().sections[0].blocks[0].notes).toEqual(['Text', '']);
    const data = JSON.parse(store.contentJson());
    expect(data.sections[0].blocks[1]).toEqual(extension);
    expect(data).toMatchObject({
      schema: 'legacy',
      vendor: { data: 1 },
      localizations: { uk: { location: 'Місто' } },
    });
    store.reset();
    expect(store.contentJson()).toBe(legacy);
  });

  it('follows the same selection after a move and never reuses ids for copies or templates', () => {
    const store = new BlockEditorStore();
    store.load(legacy, '');
    store.edit((doc) => {
      moveBlock(doc, 0, 0, 1, 1);
      const copy = duplicateBlock(doc, 1, 1, 'Another');
      copy.notes.push('New');
      insertBlock(doc, 1, { id: 'intro', title: 'Template', notes: [] });
    });
    const sections = store.doc().sections;
    expect(sections[1].blocks[1].notes).toEqual(['Text']);
    expect(sections[1].blocks[1].id).toBe(store.selectedId());
    const ids = sections.flatMap((s) => [s.id, ...s.blocks.map((b) => b.id)]);
    expect(new Set(ids).size).toBe(ids.length);
    expect(sections[1].blocks.at(-1)?.title).toBe('Template');
  });

  it('keeps malformed JSON visible and refuses to replace it with a blank document', () => {
    const store = new BlockEditorStore();
    store.load(legacy, '');
    store.raw('{');
    store.edit((doc) => doc.sections.pop());
    expect(store.invalid()).toBe(true);
    expect(store.contentJson()).toBe('{');
    store.raw(legacy);
    expect(store.invalid()).toBe(false);
  });
});
