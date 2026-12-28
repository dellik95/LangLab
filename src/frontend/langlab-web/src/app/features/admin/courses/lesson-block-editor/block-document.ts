import { newActionId } from '../../../../core/api/action-id';
import {
  LESSON_SCHEMA_V2,
  type HandbookBlock,
  type HandbookDocument,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import {
  cloneEditableBlock,
  cloneHandbookEditable,
  createEmptyHandbookDocument,
  type EditableHandbookBlock,
  type EditableHandbookDocument,
  type EditableHandbookSection,
} from './lesson-block-studio.helpers';

function ensureIds(doc: EditableHandbookDocument): EditableHandbookDocument {
  const seen = new Set<string>();
  const register = (item: { id: string }) => {
    if (typeof item.id !== 'string' || !item.id.trim() || seen.has(item.id)) {
      item.id = newActionId();
    }
    seen.add(item.id);
  };
  for (const section of doc.sections) {
    register(section);
    section.blocks.forEach(register);
  }
  return doc;
}

export function readDocument(raw: string, title: string): EditableHandbookDocument | null {
  try {
    const data: HandbookDocument = raw.trim()
      ? (JSON.parse(raw) as HandbookDocument)
      : createEmptyHandbookDocument(title);
    if (
      !Array.isArray(data?.sections) ||
      data.sections.some(
        (s) => !s || typeof s !== 'object' || (s.blocks != null && !Array.isArray(s.blocks)),
      )
    ) {
      return null;
    }
    return ensureIds(cloneHandbookEditable(data));
  } catch {
    return null;
  }
}

export function writeBlock(block: EditableHandbookBlock): HandbookBlock {
  const out: Record<string, unknown> = {
    id: block.id,
    kind: block.kind,
    title: block.title,
    layout: { ...block.layout },
    style: { ...block.style },
    behavior: { ...block.behavior },
    notes: block.notes,
  };
  if (block.tables.length > 0) out['tables'] = block.tables;
  if (block.examples.length > 0) out['examples'] = block.examples;
  if (block.dialogue.length > 0) out['dialogue'] = block.dialogue;
  if (block.callout) out['callout'] = block.callout;
  if (block.media) out['media'] = block.media;
  if (block.letters.length > 0) out['letters'] = block.letters;
  if (block.games) out['games'] = block.games;
  if (block.practice) out['practice'] = block.practice;
  if (block.quiz.length > 0) out['quiz'] = block.quiz;
  if (block.reviewList) out['reviewList'] = block.reviewList;
  if (block.mission) out['mission'] = block.mission;
  if (block.trueFalse.length > 0) out['trueFalse'] = block.trueFalse;
  if (block.categorize) out['categorize'] = block.categorize;
  if (block.listening) out['listening'] = block.listening;
  if (block.accordion.length > 0) out['accordion'] = block.accordion;
  if (block.divider) out['divider'] = block.divider;
  return out as unknown as HandbookBlock;
}

export function writeDocument(doc: EditableHandbookDocument): string {
  const payload: Record<string, unknown> = {
    schema: LESSON_SCHEMA_V2,
    location: doc.location,
    heroImageUrl: doc.heroImageUrl,
    heroLayout: doc.heroLayout,
    estimatedMinutes: doc.estimatedMinutes,
    xpReward: doc.xpReward,
    objectives: doc.objectives,
    sections: doc.sections.map((section) => ({
      id: section.id,
      label: section.label,
      title: section.title,
      description: section.description,
      layout: section.layout,
      blocks: section.blocks.map(writeBlock),
    })),
  };
  if (doc.localizations) {
    payload['localizations'] = doc.localizations;
  }
  return JSON.stringify(payload, null, 2);
}

export function createEditableSection(index: number, title: string): EditableHandbookSection {
  return {
    id: newActionId(),
    label: String(index + 1).padStart(2, '0'),
    title,
    description: '',
    layout: {
      columns: 1,
      spacing: 'normal',
      surface: 'card',
      showNumber: true,
      collapsible: true,
      defaultCollapsed: false,
    },
    blocks: [],
  };
}

export function insertBlock(
  doc: EditableHandbookDocument,
  sectionIndex: number,
  block: HandbookBlock,
  at?: number,
): EditableHandbookBlock {
  return insertBlocks(doc, sectionIndex, [block], at)[0];
}

export function insertBlocks(
  doc: EditableHandbookDocument,
  sectionIndex: number,
  blocks: readonly HandbookBlock[],
  at?: number,
): EditableHandbookBlock[] {
  if (!doc.sections.length) {
    doc.sections.push(createEditableSection(0, 'Section 1'));
  }
  const targetSection = doc.sections[sectionIndex] ?? doc.sections[0];
  const created = blocks.map((b) => cloneEditableBlock({ ...b, id: newActionId() }));
  const pos = at !== undefined && at >= 0 && at <= targetSection.blocks.length ? at : targetSection.blocks.length;
  targetSection.blocks.splice(pos, 0, ...created);
  return created;
}

export function duplicateBlock(
  doc: EditableHandbookDocument,
  sectionIndex: number,
  blockIndex: number,
  title: string,
): EditableHandbookBlock {
  const blocks = doc.sections[sectionIndex].blocks;
  const copy = structuredClone(blocks[blockIndex]);
  copy.id = newActionId();
  if (title) copy.title = title;
  blocks.splice(blockIndex + 1, 0, copy);
  return copy;
}

export function duplicateSection(
  doc: EditableHandbookDocument,
  sectionIndex: number,
  title: string,
): EditableHandbookSection {
  const copy = structuredClone(doc.sections[sectionIndex]);
  copy.id = newActionId();
  copy.title = title;
  copy.blocks = copy.blocks.map((b) => ({ ...b, id: newActionId() }));
  doc.sections.splice(sectionIndex + 1, 0, copy);
  return copy;
}

export function moveBlock(
  doc: EditableHandbookDocument,
  fromSection: number,
  fromIndex: number,
  toSection: number,
  toIndex: number,
): void {
  const src = doc.sections[fromSection]?.blocks;
  const dest = doc.sections[toSection]?.blocks;
  if (!src?.[fromIndex] || !dest || toIndex < 0 || toIndex > dest.length) return;
  const [item] = src.splice(fromIndex, 1);
  dest.splice(toIndex, 0, item);
}
