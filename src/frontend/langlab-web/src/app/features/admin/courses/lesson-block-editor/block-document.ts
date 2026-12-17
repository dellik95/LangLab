import { newActionId } from '../../../../core/api/action-id';
import type {
  HandbookBlock,
  HandbookDocument,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import {
  cloneHandbookEditable,
  createEmptyHandbookDocument,
  type EditableHandbookBlock,
  type EditableHandbookDocument,
} from './lesson-block-studio.helpers';

function ensureIds(doc: EditableHandbookDocument) {
  const seen = new Set<string>();
  const register = (item: { id: string }) => {
    if (typeof item.id !== 'string' || !item.id.trim() || seen.has(item.id))
      item.id = newActionId();
    seen.add(item.id);
  };
  for (const section of doc.sections) {
    register(section);
    section.blocks.forEach(register);
  }
  return doc;
}

export function readDocument(raw: string, title: string) {
  try {
    const data: HandbookDocument = raw.trim()
      ? JSON.parse(raw)
      : createEmptyHandbookDocument(title);
    if (
      !Array.isArray(data?.sections) ||
      data.sections.some(
        (s) => !s || typeof s !== 'object' || (s.blocks != null && !Array.isArray(s.blocks)),
      )
    )
      return null;
    return ensureIds(cloneHandbookEditable(data));
  } catch {
    return null;
  }
}

export function writeBlock(block: EditableHandbookBlock): HandbookBlock {
  return block.opaque ? { ...block.opaque, id: block.id } : block;
}

export function writeDocument(doc: EditableHandbookDocument) {
  return JSON.stringify(
    {
      ...doc,
      sections: doc.sections.map((section) => ({
        ...section,
        blocks: section.blocks.map(writeBlock),
      })),
      mission:
        doc.mission.title || doc.mission.prompt || doc.mission.criteria.length ? doc.mission : null,
      practice: Object.values(doc.practice).some((values) => values.length) ? doc.practice : null,
    },
    null,
    2,
  );
}

export function insertBlock(
  doc: EditableHandbookDocument,
  index: number,
  block: HandbookBlock,
  at?: number,
) {
  const source = createEmptyHandbookDocument();
  const section = source.sections[0];
  const fresh = cloneHandbookEditable({
    ...source,
    sections: [{ ...section, blocks: [{ ...block, id: newActionId() }] }],
  }).sections[0];
  if (!doc.sections.length) doc.sections.push({ ...fresh, blocks: [] });
  const blocks = (doc.sections[index] ?? doc.sections[0]).blocks;
  const item = fresh.blocks[0];
  blocks.splice(at ?? blocks.length, 0, item);
  return item;
}

export function duplicateBlock(
  doc: EditableHandbookDocument,
  section: number,
  index: number,
  title: string,
) {
  const blocks = doc.sections[section].blocks;
  const copy = structuredClone(blocks[index]);
  copy.id = newActionId();
  copy.title = title;
  blocks.splice(index + 1, 0, copy);
  return copy;
}

export function moveBlock(
  doc: EditableHandbookDocument,
  from: number,
  index: number,
  to: number,
  at: number,
) {
  const src = doc.sections[from]?.blocks;
  const dest = doc.sections[to]?.blocks;
  if (!src?.[index] || !dest || at < 0 || at > dest.length) return;
  dest.splice(at, 0, src.splice(index, 1)[0]);
}
