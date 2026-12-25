export const LESSON_SCHEMA_V2 = 'langlab.lesson.v2';

export interface HandbookTable {
  readonly headers: readonly string[];
  readonly rows: readonly (readonly string[])[];
  readonly readingColumns?: readonly number[] | null;
}

export interface HandbookExample {
  readonly target: string;
  readonly translation: string;
  readonly phonetics?: string | null;
  readonly ipa?: string | null;
}

export interface HandbookAlphabetLetter {
  readonly letter: string;
  readonly name: string;
  readonly word: string;
  readonly translation: string;
  readonly note: string;
}

export type HandbookBlockKind =
  | 'theory'
  | 'vocabulary'
  | 'grammar-table'
  | 'dialogue'
  | 'callout'
  | 'media'
  | 'pronunciation'
  | 'alphabet'
  | 'games'
  | 'practice'
  | 'quiz'
  | 'review-list'
  | 'mission'
  | 'true-false'
  | 'categorize'
  | 'listening'
  | 'accordion'
  | 'divider'
  | 'custom';

export type HandbookCalloutTone = 'tip' | 'culture' | 'warning' | 'grammar';

export type HandbookBlockVariant =
  | 'default'
  | 'card'
  | 'minimal'
  | 'two-column'
  | 'grid-2'
  | 'grid-3'
  | 'list'
  | 'compact-chips'
  | 'chat-bubbles'
  | 'script-list'
  | 'striped'
  | 'compact'
  | 'cards'
  | 'top'
  | 'split-left'
  | 'split-right'
  | 'banner'
  | 'left-border'
  | 'grid'
  | 'tabs'
  | 'stacked'
  | 'single-column'
  | 'line'
  | 'label'
  | 'spacer';

export type HandbookAccentTone = 'primary' | 'warm' | 'sky' | 'success' | 'rose';
export type HandbookSurface = 'default' | 'card' | 'subtle' | 'tinted' | 'transparent';
export type HandbookSpacing = 'compact' | 'normal' | 'relaxed';
export type HandbookBorderStyle = 'solid' | 'dashed' | 'none';
export type HandbookRadius = 'md' | 'xl' | '2xl';
export type HandbookHeroVariant = 'split' | 'banner' | 'minimal';

export interface HandbookBlockLayout {
  readonly variant?: HandbookBlockVariant;
  readonly colSpan?: 1 | 2 | 3 | 'full';
  readonly spacing?: HandbookSpacing;
  readonly align?: 'left' | 'center';
  readonly showTitle?: boolean;
}

export interface HandbookBlockStyle {
  readonly surface?: HandbookSurface;
  readonly accent?: HandbookAccentTone | null;
  readonly border?: HandbookBorderStyle;
  readonly radius?: HandbookRadius;
  readonly icon?: string | null;
}

export interface HandbookBlockBehavior {
  readonly collapsible?: boolean;
  readonly defaultCollapsed?: boolean;
  readonly showPhonetics?: boolean;
  readonly showTranslations?: boolean;
  readonly revealTranslationsOnClick?: boolean;
  readonly showAudio?: boolean;
  readonly interactiveWords?: boolean;
  readonly hiddenInStudentView?: boolean;
}

export interface HandbookSectionLayout {
  readonly columns?: 1 | 2 | 3;
  readonly spacing?: HandbookSpacing;
  readonly surface?: 'card' | 'flat' | 'highlighted';
  readonly showNumber?: boolean;
  readonly collapsible?: boolean;
  readonly defaultCollapsed?: boolean;
}

export interface HandbookHeroLayout {
  readonly variant?: HandbookHeroVariant;
  readonly showSummaryBanner?: boolean;
}

export interface HandbookDialogueLine {
  readonly speaker: string;
  readonly target: string;
  readonly translation: string;
  readonly note?: string | null;
}

export interface HandbookCallout {
  readonly tone: HandbookCalloutTone;
  readonly icon?: string | null;
  readonly title: string;
  readonly body: string;
}

export interface HandbookMedia {
  readonly mediaKind: 'image' | 'audio' | 'video';
  readonly url: string;
  readonly caption?: string | null;
  readonly altText?: string | null;
}

export interface HandbookGamesConfig {
  readonly showFlashcards?: boolean;
  readonly showWordMatch?: boolean;
  readonly showSentenceBuilder?: boolean;
  readonly showListeningQuiz?: boolean;
  readonly showWordScramble?: boolean;
}

export interface HandbookTrueFalseItem {
  readonly statement: string;
  readonly isTrue: boolean;
  readonly explanation?: string | null;
}

export interface HandbookCategorizeItem {
  readonly text: string;
  readonly categoryIndex: number;
}

export interface HandbookCategorizeData {
  readonly instruction?: string | null;
  readonly categories: readonly string[];
  readonly items: readonly HandbookCategorizeItem[];
}

export interface HandbookListeningData {
  readonly audioUrl?: string | null;
  readonly transcript: string;
  readonly translation?: string | null;
  readonly questions: readonly HandbookQuizQuestion[];
}

export interface HandbookAccordionItem {
  readonly title: string;
  readonly body: string;
  readonly icon?: string | null;
}

export interface HandbookDivider {
  readonly label?: string | null;
}

export interface HandbookPromptExercise {
  readonly id?: string;
  readonly prompt: string;
  readonly solution: string;
  readonly hint?: string | null;
  readonly explanation?: string | null;
  readonly accepted?: readonly string[] | null;
}

export interface HandbookPractice {
  readonly words: readonly string[];
  readonly translations: readonly HandbookPromptExercise[];
  readonly gaps: readonly HandbookPromptExercise[];
}

export interface HandbookQuizQuestion {
  readonly id?: string;
  readonly prompt: string;
  readonly options: readonly string[];
  readonly answer: number;
  readonly why: string;
}

export interface HandbookChecklistItem {
  readonly term: string;
  readonly meaning: string;
}

export interface HandbookReviewList {
  readonly title: string;
  readonly items: readonly HandbookChecklistItem[];
}

export interface HandbookMission {
  readonly title: string;
  readonly prompt: string;
  readonly criteria: readonly string[];
}

export interface HandbookBlock {
  readonly id?: string;
  readonly kind?: HandbookBlockKind;
  readonly title: string;
  readonly accent?: HandbookAccentTone | null;
  readonly icon?: string | null;
  readonly layout?: HandbookBlockLayout | null;
  readonly style?: HandbookBlockStyle | null;
  readonly behavior?: HandbookBlockBehavior | null;
  readonly notes: readonly string[];
  readonly tables?: readonly HandbookTable[] | null;
  readonly examples?: readonly HandbookExample[] | null;
  readonly dialogue?: readonly HandbookDialogueLine[] | null;
  readonly callout?: HandbookCallout | null;
  readonly media?: HandbookMedia | null;
  readonly letters?: readonly HandbookAlphabetLetter[] | null;
  readonly games?: HandbookGamesConfig | null;
  readonly practice?: HandbookPractice | null;
  readonly quiz?: readonly HandbookQuizQuestion[] | null;
  readonly reviewList?: HandbookReviewList | null;
  readonly mission?: HandbookMission | null;
  readonly trueFalse?: readonly HandbookTrueFalseItem[] | null;
  readonly categorize?: HandbookCategorizeData | null;
  readonly listening?: HandbookListeningData | null;
  readonly accordion?: readonly HandbookAccordionItem[] | null;
  readonly divider?: HandbookDivider | null;
}

export interface HandbookSection {
  readonly id: string;
  readonly label: string;
  readonly title: string;
  readonly description: string;
  readonly layout?: HandbookSectionLayout | null;
  readonly blocks: readonly HandbookBlock[];
  readonly letters?: readonly HandbookAlphabetLetter[] | null;
}

export interface HandbookLocalizedDocument {
  readonly location?: string | null;
  readonly objectives?: readonly string[];
  readonly sections?: readonly HandbookSection[];
  readonly practice?: HandbookPractice | null;
  readonly quiz?: readonly HandbookQuizQuestion[];
  readonly reviewLists?: readonly HandbookReviewList[];
  readonly mission?: HandbookMission | null;
}

export interface HandbookDocument {
  readonly schema: string;
  readonly location: string;
  readonly heroImageUrl?: string | null;
  readonly heroLayout?: HandbookHeroLayout | null;
  readonly estimatedMinutes: number;
  readonly xpReward: number;
  readonly objectives: readonly string[];
  readonly sections: readonly HandbookSection[];
  readonly practice?: HandbookPractice | null;
  readonly quiz: readonly HandbookQuizQuestion[];
  readonly reviewLists: readonly HandbookReviewList[];
  readonly mission?: HandbookMission | null;
  readonly localizations?: Readonly<Record<string, HandbookLocalizedDocument>> | null;
}

export function detectBlockKind(block: HandbookBlock): HandbookBlockKind {
  if (block.kind && !(block.kind === 'alphabet' && !(block.letters && block.letters.length > 0))) {
    return block.kind;
  }
  if (block.letters && block.letters.length > 0) return 'alphabet';
  if (block.games) return 'games';
  if (block.practice) return 'practice';
  if (block.quiz && block.quiz.length > 0) return 'quiz';
  if (block.reviewList) return 'review-list';
  if (block.mission) return 'mission';
  if (block.trueFalse && block.trueFalse.length > 0) return 'true-false';
  if (block.categorize) return 'categorize';
  if (block.listening) return 'listening';
  if (block.accordion && block.accordion.length > 0) return 'accordion';
  if (block.divider) return 'divider';
  if (block.dialogue && block.dialogue.length > 0) return 'dialogue';
  if (block.callout && !(block.notes && block.notes.length > 0) && !(block.tables && block.tables.length > 0)) return 'callout';
  if (block.media && !(block.notes && block.notes.length > 0) && !(block.tables && block.tables.length > 0)) return 'media';
  if (block.tables && block.tables.length > 0 && !(block.notes && block.notes.length > 0)) return 'grammar-table';
  if (block.examples && block.examples.length > 0 && !(block.notes && block.notes.length > 0)) return 'vocabulary';
  return 'theory';
}

export function handbookFlashcards(hb: HandbookDocument): readonly HandbookExample[] {
  const seen = new Set<string>();
  const cards: HandbookExample[] = [];

  const add = (target: string, translation: string, phonetics?: string | null, ipa?: string | null) => {
    const clean = target.trim();
    const tr = translation.trim();
    if (!clean || !tr || seen.has(clean.toLowerCase())) return;
    seen.add(clean.toLowerCase());
    cards.push({ target: clean, translation: tr, phonetics, ipa });
  };

  for (const sec of hb.sections) {
    for (const block of sec.blocks) {
      for (const ex of block.examples ?? []) {
        add(ex.target, ex.translation, ex.phonetics, ex.ipa);
      }
      if (block.reviewList) {
        for (const item of block.reviewList.items) {
          if (item.meaning) add(item.term, item.meaning);
        }
      }
    }
  }

  for (const list of hb.reviewLists ?? []) {
    for (const item of list.items) {
      if (item.meaning) add(item.term, item.meaning);
    }
  }

  if (cards.length < 6) {
    for (const sec of hb.sections) {
      for (const block of sec.blocks) {
        for (const ltr of block.letters ?? []) {
          add(ltr.word, ltr.translation);
        }
      }
      for (const ltr of sec.letters ?? []) {
        add(ltr.word, ltr.translation);
      }
    }
  }

  return cards.slice(0, 14);
}

/**
 * Normalizes any lesson document (including v1 payloads with section.letters or top-level
 * practice / quiz / reviewLists / mission) into the unified langlab.lesson.v2 block tree.
 */
export function normalizeHandbookDocument(doc: Partial<HandbookDocument>): HandbookDocument {
  const isAlreadyV2 = doc.schema === LESSON_SCHEMA_V2;
  const rawSections = Array.isArray(doc.sections) ? doc.sections : [];

  const sections: HandbookSection[] = rawSections.map((sec, sIdx) => {
    const secId = sec.id?.trim() || `sec-${sIdx + 1}`;
    const blocks: HandbookBlock[] = [];

    if (!isAlreadyV2 && sec.letters && sec.letters.length > 0) {
      blocks.push({
        id: `${secId}-alphabet`,
        kind: 'alphabet',
        title: '',
        layout: { showTitle: false },
        notes: [],
        letters: sec.letters,
      });
    }

    for (let bIdx = 0; bIdx < (sec.blocks ?? []).length; bIdx++) {
      const b = sec.blocks[bIdx];
      const kind = detectBlockKind(b);
      const style: HandbookBlockStyle | null =
        b.style || b.accent || b.icon
          ? {
              surface: b.style?.surface,
              accent: b.style?.accent ?? b.accent ?? null,
              border: b.style?.border,
              radius: b.style?.radius,
              icon: b.style?.icon ?? b.icon ?? null,
            }
          : null;
      blocks.push({
        ...b,
        id: b.id?.trim() || `${secId}-blk-${bIdx + 1}`,
        kind,
        title: b.title ?? '',
        notes: Array.isArray(b.notes) ? b.notes : [],
        style,
      });
    }

    return {
      id: secId,
      label: sec.label || String(sIdx + 1).padStart(2, '0'),
      title: sec.title ?? '',
      description: sec.description ?? '',
      layout: sec.layout ?? null,
      blocks,
    };
  });

  if (!isAlreadyV2) {
    const liftedActivityBlocks: HandbookBlock[] = [];

    const tempDoc: HandbookDocument = {
      schema: LESSON_SCHEMA_V2,
      location: doc.location ?? '',
      heroImageUrl: doc.heroImageUrl ?? null,
      heroLayout: doc.heroLayout ?? null,
      estimatedMinutes: doc.estimatedMinutes ?? 15,
      xpReward: doc.xpReward ?? 50,
      objectives: Array.isArray(doc.objectives) ? doc.objectives : [],
      sections,
      practice: doc.practice ?? null,
      quiz: Array.isArray(doc.quiz) ? doc.quiz : [],
      reviewLists: Array.isArray(doc.reviewLists) ? doc.reviewLists : [],
      mission: doc.mission ?? null,
      localizations: doc.localizations ?? null,
    };

    const hasExplicitGames = sections.some((s) => s.blocks.some((b) => detectBlockKind(b) === 'games'));
    if (!hasExplicitGames && handbookFlashcards(tempDoc).length > 0) {
      liftedActivityBlocks.push({
        id: 'lifted-games',
        kind: 'games',
        title: '',
        notes: [],
        games: { showFlashcards: true, showWordMatch: true, showSentenceBuilder: true },
      });
    }

    const p = doc.practice;
    if (p && (p.words?.length || p.gaps?.length || p.translations?.length)) {
      liftedActivityBlocks.push({
        id: 'lifted-practice',
        kind: 'practice',
        title: '',
        notes: [],
        practice: {
          words: p.words ?? [],
          gaps: p.gaps ?? [],
          translations: p.translations ?? [],
        },
      });
    }

    if (Array.isArray(doc.quiz) && doc.quiz.length > 0) {
      liftedActivityBlocks.push({
        id: 'lifted-quiz',
        kind: 'quiz',
        title: '',
        notes: [],
        quiz: doc.quiz,
      });
    }

    if (Array.isArray(doc.reviewLists) && doc.reviewLists.length > 0) {
      doc.reviewLists.forEach((rl, idx) => {
        liftedActivityBlocks.push({
          id: `lifted-review-${idx + 1}`,
          kind: 'review-list',
          title: rl.title,
          notes: [],
          reviewList: rl,
        });
      });
    }

    if (doc.mission && (doc.mission.title || doc.mission.prompt || doc.mission.criteria?.length)) {
      liftedActivityBlocks.push({
        id: 'lifted-mission',
        kind: 'mission',
        title: doc.mission.title,
        notes: [],
        mission: doc.mission,
      });
    }

    if (liftedActivityBlocks.length > 0) {
      sections.push({
        id: 'activities',
        label: String(sections.length + 1).padStart(2, '0'),
        title: '',
        description: '',
        layout: { columns: 1, surface: 'flat', showNumber: false, collapsible: false },
        blocks: liftedActivityBlocks,
      });
    }
  }

  return {
    schema: LESSON_SCHEMA_V2,
    location: doc.location ?? '',
    heroImageUrl:
      typeof doc.heroImageUrl === 'string' && doc.heroImageUrl.trim().length > 0
        ? doc.heroImageUrl.trim()
        : null,
    heroLayout: doc.heroLayout ?? null,
    estimatedMinutes: doc.estimatedMinutes ?? 15,
    xpReward: doc.xpReward ?? 50,
    objectives: Array.isArray(doc.objectives) ? doc.objectives : [],
    sections,
    practice: null,
    quiz: [],
    reviewLists: [],
    mission: null,
    localizations: doc.localizations ?? null,
  };
}

export interface MatchAttempt {
  readonly answers: Readonly<Record<number, number>>;
  readonly round: number;
}

export interface SentenceAnswer {
  readonly pickedIds: readonly number[];
  readonly feedback: 'idle' | 'correct' | 'wrong';
  readonly solved: boolean;
}

export interface SentenceAttempt {
  readonly index: number;
  readonly answers: Readonly<Record<number, SentenceAnswer>>;
}

export interface TrainerChange<T> {
  readonly attempt: T;
  readonly completed: boolean;
  readonly reset?: boolean;
}

export interface LessonProgressState {
  readonly completedSections: readonly string[];
  readonly studiedWords: readonly string[];
  readonly quizAnswers: Readonly<Record<string, number>>;
  readonly gapInputs: Readonly<Record<string, string>>;
  readonly gapSolved: readonly number[];
  readonly translationInputs: Readonly<Record<string, string>>;
  readonly translationSolved: readonly number[];
  readonly trueFalseAnswers: Readonly<Record<string, boolean>>;
  readonly categorizeSolved: readonly number[];
  readonly listeningAnswers: Readonly<Record<string, number>>;
  readonly checklistDone: readonly string[];
  readonly missionCriteria: readonly number[];
  readonly missionText: string;
  readonly matchAttempt?: MatchAttempt;
  readonly sentenceAttempt?: SentenceAttempt;
  readonly matchGameDone?: boolean;
  readonly sentenceGameDone?: boolean;
  readonly lastAnchorId?: string | null;
}

export interface LessonProgressChangeEvent {
  readonly resetTrainer?: boolean;
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly stateJson: string;
  readonly lastSectionId?: string | null;
}

export { EMPTY_PROGRESS_STATE, parseProgressState } from './lesson-state';

export function parseHandbookJson(
  raw: string | null | undefined,
  locale?: string | null,
): HandbookDocument | null {
  if (!raw || raw.trim().length === 0) {
    return null;
  }
  try {
    const parsed = JSON.parse(raw) as Partial<HandbookDocument>;
    if (!parsed || typeof parsed !== 'object' || !Array.isArray(parsed.sections)) {
      return null;
    }

    const normalizedLocale = locale?.trim().toLowerCase() ?? '';
    const overlay =
      normalizedLocale && parsed.localizations && typeof parsed.localizations === 'object'
        ? parsed.localizations[normalizedLocale]
        : undefined;

    const merged: Partial<HandbookDocument> = {
      schema: parsed.schema ?? 'langlab.handbook.v1',
      location: overlay?.location ?? parsed.location ?? '',
      heroImageUrl: parsed.heroImageUrl ?? null,
      heroLayout: parsed.heroLayout ?? null,
      estimatedMinutes: parsed.estimatedMinutes ?? 15,
      xpReward: parsed.xpReward ?? 50,
      objectives: Array.isArray(overlay?.objectives) ? overlay.objectives : (parsed.objectives ?? []),
      sections:
        Array.isArray(overlay?.sections) && overlay.sections.length > 0
          ? overlay.sections
          : (parsed.sections ?? []),
      practice: overlay?.practice !== undefined ? overlay.practice : (parsed.practice ?? null),
      quiz: Array.isArray(overlay?.quiz) ? overlay.quiz : (parsed.quiz ?? []),
      reviewLists: Array.isArray(overlay?.reviewLists) ? overlay.reviewLists : (parsed.reviewLists ?? []),
      mission: overlay?.mission !== undefined ? overlay.mission : (parsed.mission ?? null),
      localizations: parsed.localizations ?? null,
    };

    return normalizeHandbookDocument(merged);
  } catch {
    return null;
  }
}

export function normalizeAnswer(value: string): string {
  return value
    .trim()
    .toLowerCase()
    .replace(/[¡¿.,!?;:«»"']/g, '')
    .replace(/\s+/g, ' ');
}
