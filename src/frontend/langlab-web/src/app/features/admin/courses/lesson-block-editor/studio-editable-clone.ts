import { newActionId } from '../../../../core/api/action-id';
import {
  detectBlockKind,
  LESSON_SCHEMA_V2,
  normalizeHandbookDocument,
  type HandbookAccordionItem,
  type HandbookAccentTone,
  type HandbookBlock,
  type HandbookBlockBehavior,
  type HandbookBlockKind,
  type HandbookBlockLayout,
  type HandbookBlockStyle,
  type HandbookBlockVariant,
  type HandbookCallout,
  type HandbookCategorizeData,
  type HandbookDialogueLine,
  type HandbookDivider,
  type HandbookDocument,
  type HandbookExample,
  type HandbookGamesConfig,
  type HandbookHeroLayout,
  type HandbookListeningData,
  type HandbookMedia,
  type HandbookMission,
  type HandbookPractice,
  type HandbookQuizQuestion,
  type HandbookReviewList,
  type HandbookSectionLayout,
  type HandbookTable,
  type HandbookTrueFalseItem,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import { VARIANT_OPTIONS_BY_KIND } from './studio-palette.constants';

export interface EditableHandbookBlock {
  id: string;
  kind: HandbookBlockKind;
  title: string;
  layout: {
    variant: HandbookBlockVariant;
    colSpan: 1 | 2 | 3 | 'full';
    spacing: 'compact' | 'normal' | 'relaxed';
    align: 'left' | 'center';
    showTitle: boolean;
  };
  style: {
    surface: 'default' | 'card' | 'subtle' | 'tinted' | 'transparent';
    accent: HandbookAccentTone;
    border: 'solid' | 'dashed' | 'none';
    radius: 'md' | 'xl' | '2xl';
    icon: string | null;
  };
  behavior: {
    collapsible: boolean;
    defaultCollapsed: boolean;
    showPhonetics: boolean;
    showTranslations: boolean;
    revealTranslationsOnClick: boolean;
    showAudio: boolean;
    interactiveWords: boolean;
    hiddenInStudentView: boolean;
  };
  notes: string[];
  tables: { headers: string[]; rows: string[][]; readingColumns?: number[] | null }[];
  examples: { target: string; translation: string; phonetics: string; ipa: string }[];
  dialogue: { speaker: string; target: string; translation: string; note: string }[];
  callout: { tone: HandbookCallout['tone']; icon: string | null; title: string; body: string } | null;
  media: { mediaKind: HandbookMedia['mediaKind']; url: string; caption: string; altText: string } | null;
  letters: { letter: string; name: string; word: string; translation: string; note: string }[];
  games: {
    showFlashcards: boolean;
    showWordMatch: boolean;
    showSentenceBuilder: boolean;
    showListeningQuiz: boolean;
    showWordScramble: boolean;
  } | null;
  practice: {
    words: string[];
    gaps: { prompt: string; solution: string; hint?: string | null; explanation?: string | null; accepted?: string[] | null }[];
    translations: { prompt: string; solution: string; hint?: string | null; explanation?: string | null; accepted?: string[] | null }[];
  } | null;
  quiz: { id?: string; prompt: string; options: string[]; answer: number; why: string }[];
  reviewList: { title: string; items: { term: string; meaning: string }[] } | null;
  mission: { title: string; prompt: string; criteria: string[] } | null;
  trueFalse: { statement: string; isTrue: boolean; explanation: string }[];
  categorize: { instruction: string; categories: string[]; items: { text: string; categoryIndex: number }[] } | null;
  listening: {
    audioUrl: string;
    transcript: string;
    translation: string;
    questions: { id?: string; prompt: string; options: string[]; answer: number; why: string }[];
  } | null;
  accordion: { title: string; body: string; icon: string | null }[];
  divider: { label: string } | null;
}

export interface EditableHandbookSection {
  id: string;
  label: string;
  title: string;
  description: string;
  layout: {
    columns: 1 | 2 | 3;
    spacing: 'compact' | 'normal' | 'relaxed';
    surface: 'card' | 'flat' | 'highlighted';
    showNumber: boolean;
    collapsible: boolean;
    defaultCollapsed: boolean;
  };
  blocks: EditableHandbookBlock[];
}

export interface EditableHandbookDocument {
  schema: string;
  location: string;
  heroImageUrl: string | null;
  heroLayout: {
    variant: 'split' | 'banner' | 'minimal';
    showSummaryBanner: boolean;
  };
  estimatedMinutes: number;
  xpReward: number;
  objectives: string[];
  sections: EditableHandbookSection[];
  localizations?: HandbookDocument['localizations'];
}

export function cloneEditableBlock(b: HandbookBlock): EditableHandbookBlock {
  const kind = detectBlockKind(b);
  const defaultVariant = VARIANT_OPTIONS_BY_KIND[kind]?.[0]?.value ?? 'default';
  const layout: HandbookBlockLayout | null | undefined = b.layout;
  const style: HandbookBlockStyle | null | undefined = b.style;
  const behavior: HandbookBlockBehavior | null | undefined = b.behavior;
  return {
    id: b.id?.trim() || newActionId(),
    kind,
    title: b.title || '',
    layout: {
      variant: layout?.variant ?? defaultVariant,
      colSpan: layout?.colSpan ?? 'full',
      spacing: layout?.spacing ?? 'normal',
      align: layout?.align ?? 'left',
      showTitle: layout?.showTitle !== false,
    },
    style: {
      surface: style?.surface ?? 'default',
      accent: style?.accent ?? b.accent ?? 'primary',
      border: style?.border ?? 'solid',
      radius: style?.radius ?? 'xl',
      icon: style?.icon ?? b.icon ?? null,
    },
    behavior: {
      collapsible: behavior?.collapsible === true,
      defaultCollapsed: behavior?.defaultCollapsed === true,
      showPhonetics: behavior?.showPhonetics !== false,
      showTranslations: behavior?.showTranslations !== false,
      revealTranslationsOnClick: behavior?.revealTranslationsOnClick === true,
      showAudio: behavior?.showAudio !== false,
      interactiveWords: behavior?.interactiveWords !== false,
      hiddenInStudentView: behavior?.hiddenInStudentView === true,
    },
    notes: [...(b.notes ?? [])],
    tables: (b.tables ?? []).map((t: HandbookTable) => ({
      headers: [...t.headers],
      rows: t.rows.map((r) => [...r]),
      readingColumns: t.readingColumns ? [...t.readingColumns] : null,
    })),
    examples: (b.examples ?? []).map((e: HandbookExample) => ({
      target: e.target ?? '',
      translation: e.translation ?? '',
      phonetics: e.phonetics ?? '',
      ipa: e.ipa ?? '',
    })),
    dialogue: (b.dialogue ?? []).map((d: HandbookDialogueLine) => ({
      speaker: d.speaker ?? '',
      target: d.target ?? '',
      translation: d.translation ?? '',
      note: d.note ?? '',
    })),
    callout: b.callout
      ? {
          tone: b.callout.tone ?? 'tip',
          icon: b.callout.icon ?? null,
          title: b.callout.title ?? '',
          body: b.callout.body ?? '',
        }
      : null,
    media: b.media
      ? {
          mediaKind: b.media.mediaKind ?? 'image',
          url: b.media.url ?? '',
          caption: b.media.caption ?? '',
          altText: b.media.altText ?? '',
        }
      : null,
    letters: (b.letters ?? []).map((l) => ({
      letter: l.letter ?? '',
      name: l.name ?? '',
      word: l.word ?? '',
      translation: l.translation ?? '',
      note: l.note ?? '',
    })),
    games:
      kind === 'games' || b.games
        ? {
            showFlashcards: (b.games as HandbookGamesConfig | null)?.showFlashcards !== false,
            showWordMatch: (b.games as HandbookGamesConfig | null)?.showWordMatch !== false,
            showSentenceBuilder: (b.games as HandbookGamesConfig | null)?.showSentenceBuilder !== false,
            showListeningQuiz: (b.games as HandbookGamesConfig | null)?.showListeningQuiz !== false,
            showWordScramble: (b.games as HandbookGamesConfig | null)?.showWordScramble !== false,
          }
        : null,
    practice:
      kind === 'practice' || b.practice
        ? {
            words: [...((b.practice as HandbookPractice | null)?.words ?? [])],
            gaps: ((b.practice as HandbookPractice | null)?.gaps ?? []).map((g) => ({
              prompt: g.prompt ?? '',
              solution: g.solution ?? '',
              hint: g.hint ?? null,
              explanation: g.explanation ?? null,
              accepted: g.accepted ? [...g.accepted] : null,
            })),
            translations: ((b.practice as HandbookPractice | null)?.translations ?? []).map((t) => ({
              prompt: t.prompt ?? '',
              solution: t.solution ?? '',
              hint: t.hint ?? null,
              explanation: t.explanation ?? null,
              accepted: t.accepted ? [...t.accepted] : null,
            })),
          }
        : null,
    quiz: (b.quiz ?? []).map((q: HandbookQuizQuestion) => ({
      id: q.id,
      prompt: q.prompt ?? '',
      options: [...(q.options ?? ['', '', ''])],
      answer: q.answer ?? 0,
      why: q.why ?? '',
    })),
    reviewList:
      kind === 'review-list' || b.reviewList
        ? {
            title: (b.reviewList as HandbookReviewList | null)?.title ?? b.title ?? '',
            items: ((b.reviewList as HandbookReviewList | null)?.items ?? []).map((it) => ({
              term: it.term ?? '',
              meaning: it.meaning ?? '',
            })),
          }
        : null,
    mission:
      kind === 'mission' || b.mission
        ? {
            title: (b.mission as HandbookMission | null)?.title ?? b.title ?? '',
            prompt: (b.mission as HandbookMission | null)?.prompt ?? '',
            criteria: [...((b.mission as HandbookMission | null)?.criteria ?? [])],
          }
        : null,
    trueFalse: (b.trueFalse ?? []).map((tf: HandbookTrueFalseItem) => ({
      statement: tf.statement ?? '',
      isTrue: tf.isTrue !== false,
      explanation: tf.explanation ?? '',
    })),
    categorize:
      kind === 'categorize' || b.categorize
        ? {
            instruction: (b.categorize as HandbookCategorizeData | null)?.instruction ?? '',
            categories: [...((b.categorize as HandbookCategorizeData | null)?.categories ?? ['A', 'B'])],
            items: ((b.categorize as HandbookCategorizeData | null)?.items ?? []).map((it) => ({
              text: it.text ?? '',
              categoryIndex: it.categoryIndex ?? 0,
            })),
          }
        : null,
    listening:
      kind === 'listening' || b.listening
        ? {
            audioUrl: (b.listening as HandbookListeningData | null)?.audioUrl ?? '',
            transcript: (b.listening as HandbookListeningData | null)?.transcript ?? '',
            translation: (b.listening as HandbookListeningData | null)?.translation ?? '',
            questions: ((b.listening as HandbookListeningData | null)?.questions ?? []).map((q) => ({
              id: q.id,
              prompt: q.prompt ?? '',
              options: [...(q.options ?? ['', '', ''])],
              answer: q.answer ?? 0,
              why: q.why ?? '',
            })),
          }
        : null,
    accordion: (b.accordion ?? []).map((acc: HandbookAccordionItem) => ({
      title: acc.title ?? '',
      body: acc.body ?? '',
      icon: acc.icon ?? null,
    })),
    divider:
      kind === 'divider' || b.divider
        ? { label: (b.divider as HandbookDivider | null)?.label ?? '' }
        : null,
  };
}

export function cloneHandbookEditable(raw: HandbookDocument): EditableHandbookDocument {
  const doc = normalizeHandbookDocument(raw);
  const heroLayout: HandbookHeroLayout | null | undefined = doc.heroLayout;
  return {
    schema: LESSON_SCHEMA_V2,
    location: doc.location || '',
    heroImageUrl: doc.heroImageUrl ?? null,
    heroLayout: {
      variant: heroLayout?.variant ?? 'split',
      showSummaryBanner: heroLayout?.showSummaryBanner !== false,
    },
    estimatedMinutes: doc.estimatedMinutes || 15,
    xpReward: doc.xpReward || 60,
    objectives: [...(doc.objectives ?? [])],
    sections: (doc.sections ?? []).map((sec, sIdx) => {
      const sl: HandbookSectionLayout | null | undefined = sec.layout;
      return {
        id: sec.id || newActionId(),
        label: sec.label || String(sIdx + 1).padStart(2, '0'),
        title: sec.title || '',
        description: sec.description || '',
        layout: {
          columns: sl?.columns ?? 1,
          spacing: sl?.spacing ?? 'normal',
          surface: sl?.surface ?? 'card',
          showNumber: sl?.showNumber !== false,
          collapsible: sl?.collapsible !== false,
          defaultCollapsed: sl?.defaultCollapsed === true,
        },
        blocks: (sec.blocks ?? []).map(cloneEditableBlock),
      };
    }),
    localizations: doc.localizations ?? null,
  };
}
