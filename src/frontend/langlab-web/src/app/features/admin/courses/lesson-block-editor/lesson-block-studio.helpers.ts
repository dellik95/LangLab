import { newActionId } from '../../../../core/api/action-id';
import {
  HandbookAlphabetLetter,
  HandbookBlock,
  HandbookBlockKind,
  HandbookCallout,
  HandbookDialogueLine,
  HandbookDocument,
  HandbookExample,
  HandbookMedia,
  HandbookMission,
  HandbookQuizQuestion,
  HandbookReviewList,
  HandbookTable,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import { UiIconName } from '../../../../shared/ui';

export interface PaletteBlockPreset {
  readonly kind: HandbookBlockKind;
  readonly labelKey: string;
  readonly descKey: string;
  readonly icon: UiIconName;
  readonly toneClass: string;
}

export const STUDIO_BLOCK_PALETTE: readonly PaletteBlockPreset[] = [
  {
    kind: 'theory',
    labelKey: 'studio.blockTheory',
    descKey: 'studio.blockTheoryDesc',
    icon: 'book-open',
    toneClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
  },
  {
    kind: 'vocabulary',
    labelKey: 'studio.blockVocabulary',
    descKey: 'studio.blockVocabularyDesc',
    icon: 'sparkles',
    toneClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
  },
  {
    kind: 'grammar-table',
    labelKey: 'studio.blockGrammarTable',
    descKey: 'studio.blockGrammarTableDesc',
    icon: 'layers',
    toneClass: 'bg-[var(--color-pastel-lavender)] text-[var(--color-primary)]',
  },
  {
    kind: 'dialogue',
    labelKey: 'studio.blockDialogue',
    descKey: 'studio.blockDialogueDesc',
    icon: 'message',
    toneClass: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
  },
  {
    kind: 'callout',
    labelKey: 'studio.blockCallout',
    descKey: 'studio.blockCalloutDesc',
    icon: 'lightbulb',
    toneClass: 'bg-[var(--color-warning-soft)] text-[var(--color-warning)]',
  },
  {
    kind: 'media',
    labelKey: 'studio.blockMedia',
    descKey: 'studio.blockMediaDesc',
    icon: 'image',
    toneClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
  },
  {
    kind: 'pronunciation',
    labelKey: 'studio.blockPronunciation',
    descKey: 'studio.blockPronunciationDesc',
    icon: 'play',
    toneClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
  },
  {
    kind: 'alphabet',
    labelKey: 'studio.blockAlphabet',
    descKey: 'studio.blockAlphabetDesc',
    icon: 'globe',
    toneClass: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
  },
  {
    kind: 'custom',
    labelKey: 'studio.blockCustom',
    descKey: 'studio.blockCustomDesc',
    icon: 'sliders',
    toneClass: 'bg-[var(--color-pastel-lavender)] text-[var(--color-primary)]',
  },
];

export function detectBlockKind(block: HandbookBlock): HandbookBlockKind {
  if (block.kind) return block.kind;
  if (block.dialogue && block.dialogue.length > 0) return 'dialogue';
  if (block.callout) return 'callout';
  if (block.media) return 'media';
  if (block.tables && block.tables.length > 0) return 'grammar-table';
  if (block.examples && block.examples.length > 0) return 'vocabulary';
  return 'theory';
}

export function blockKindIcon(kind: HandbookBlockKind): UiIconName {
  return STUDIO_BLOCK_PALETTE.find((p) => p.kind === kind)?.icon ?? 'layers';
}

export function createDefaultBlock(kind: HandbookBlockKind): HandbookBlock {
  const block = { id: newActionId(), kind, title: '', notes: [] };
  switch (kind) {
    case 'vocabulary': return { ...block, examples: [{ target: '', translation: '' }] };
    case 'grammar-table': return { ...block, tables: [{ headers: ['', ''], rows: [['', '']] }] };
    case 'dialogue': return { ...block, dialogue: [{ speaker: '', target: '', translation: '' }] };
    case 'callout': return { ...block, callout: { tone: 'tip', title: '', body: '' } };
    case 'media': return { ...block, media: { mediaKind: 'image', url: '' } };
    default: return block;
  }
}

export function createDefaultAlphabetLetters(): readonly HandbookAlphabetLetter[] {
  return [{ letter: '', name: '', word: '', translation: '', note: '' }];
}

export function createEmptyHandbookDocument(title = ''): HandbookDocument {
  return {
    schema: 'langlab.handbook.v1',
    location: '', estimatedMinutes: 15, xpReward: 50, objectives: [],
    sections: [{
      id: newActionId(), label: '01', title, description: '',
      blocks: [createDefaultBlock('theory')],
    }],
    practice: null, quiz: [], reviewLists: [], mission: null,
  };
}

export function cloneHandbookEditable(doc: HandbookDocument): {
  schema: string;
  location: string;
  heroImageUrl: string | null;
  estimatedMinutes: number;
  xpReward: number;
  objectives: string[];
  sections: {
    id: string;
    label: string;
    title: string;
    description: string;
    blocks: {
      id: string;
      opaque?: HandbookBlock;
      kind: HandbookBlockKind;
      title: string;
      accent?: 'primary' | 'warm' | 'sky' | 'success' | 'rose' | null;
      icon?: string | null;
      notes: string[];
      tables: { headers: string[]; rows: string[][] }[];
      examples: { target: string; translation: string; phonetics: string; ipa: string }[];
      dialogue: { speaker: string; target: string; translation: string; note: string }[];
      callout: HandbookCallout | null;
      media: HandbookMedia | null;
    }[];
    letters: { letter: string; name: string; word: string; translation: string; note: string }[];
  }[];
  practice: {
    words: string[];
    gaps: { prompt: string; solution: string }[];
    translations: { prompt: string; solution: string }[];
  };
  quiz: { prompt: string; options: string[]; answer: number; why: string }[];
  reviewLists: { title: string; items: { term: string; meaning: string }[] }[];
  mission: HandbookMission;
} {
  return {
    ...doc,
    schema: doc.schema || 'langlab.handbook.v1',
    location: doc.location || '',
    heroImageUrl: doc.heroImageUrl ?? null,
    estimatedMinutes: doc.estimatedMinutes || 15,
    xpReward: doc.xpReward || 60,
    objectives: [...(doc.objectives ?? [])],
    sections: (doc.sections ?? []).map((sec, sIdx) => ({
      ...sec,
      id: sec.id || newActionId(),
      label: sec.label || `0${sIdx + 1}`,
      title: sec.title || '',
      description: sec.description || '',
      letters: (sec.letters ?? []).map((l) => ({
        ...l,
        letter: l.letter ?? '',
        name: l.name ?? '',
        word: l.word ?? '',
        translation: l.translation ?? '',
        note: l.note ?? '',
      })),
      blocks: (sec.blocks ?? []).map((b) => ({
        ...b,
        id: b.id || newActionId(),
        opaque: b.kind && !STUDIO_BLOCK_PALETTE.some(p => p.kind === b.kind) ? b : undefined,
        kind: detectBlockKind(b),
        title: b.title || '',
        accent: b.accent ?? null,
        icon: b.icon ?? null,
        notes: [...(b.notes ?? [])],
        tables: (b.tables ?? []).map((t: HandbookTable) => ({
          ...t,
          headers: [...t.headers],
          rows: t.rows.map((r) => [...r]),
        })),
        examples: (b.examples ?? []).map((e: HandbookExample) => ({
          ...e,
          target: e.target ?? '',
          translation: e.translation ?? '',
          phonetics: e.phonetics ?? '',
          ipa: e.ipa ?? '',
        })),
        dialogue: (b.dialogue ?? []).map((d: HandbookDialogueLine) => ({
          ...d,
          speaker: d.speaker ?? '',
          target: d.target ?? '',
          translation: d.translation ?? '',
          note: d.note ?? '',
        })),
        callout: b.callout ? { ...b.callout } : null,
        media: b.media ? { ...b.media } : null,
      })),
    })),
    practice: {
      ...doc.practice,
      words: [...(doc.practice?.words ?? [])],
      gaps: (doc.practice?.gaps ?? []).map((g) => ({ ...g })),
      translations: (doc.practice?.translations ?? []).map((t) => ({ ...t })),
    },
    quiz: (doc.quiz ?? []).map((q: HandbookQuizQuestion) => ({
      ...q,
      prompt: q.prompt,
      options: [...q.options],
      answer: q.answer,
      why: q.why ?? '',
    })),
    reviewLists: (doc.reviewLists ?? []).map((rl: HandbookReviewList) => ({
      ...rl,
      title: rl.title,
      items: rl.items.map((it) => ({ ...it })),
    })),
    mission: doc.mission
      ? { ...doc.mission, criteria: [...doc.mission.criteria] }
      : { title: '', prompt: '', criteria: [] },
  };
}

export type EditableHandbookDocument = ReturnType<typeof cloneHandbookEditable>;
export type EditableHandbookBlock = EditableHandbookDocument['sections'][number]['blocks'][number];
