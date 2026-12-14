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
  | 'custom';

export type HandbookCalloutTone = 'tip' | 'culture' | 'warning' | 'grammar';

export interface HandbookDialogueLine {
  readonly speaker: string;
  readonly target: string;
  readonly translation: string;
  readonly note?: string | null;
}

export interface HandbookCallout {
  readonly tone: HandbookCalloutTone;
  readonly title: string;
  readonly body: string;
}

export interface HandbookMedia {
  readonly mediaKind: 'image' | 'audio' | 'video';
  readonly url: string;
  readonly caption?: string | null;
  readonly altText?: string | null;
}

export interface HandbookBlock {
  readonly id?: string;
  readonly kind?: HandbookBlockKind;
  readonly title: string;
  readonly accent?: 'primary' | 'warm' | 'sky' | 'success' | 'rose' | null;
  readonly icon?: string | null;
  readonly notes: readonly string[];
  readonly tables?: readonly HandbookTable[] | null;
  readonly examples?: readonly HandbookExample[] | null;
  readonly dialogue?: readonly HandbookDialogueLine[] | null;
  readonly callout?: HandbookCallout | null;
  readonly media?: HandbookMedia | null;
}

export interface HandbookSection {
  readonly id: string;
  readonly label: string;
  readonly title: string;
  readonly description: string;
  readonly blocks: readonly HandbookBlock[];
  readonly letters?: readonly HandbookAlphabetLetter[] | null;
}

export interface HandbookPromptExercise {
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
    }
  }

  for (const list of hb.reviewLists) {
    for (const item of list.items) {
      if (item.meaning) {
        add(item.term, item.meaning);
      }
    }
  }

  if (cards.length < 6) {
    for (const ltr of hb.sections.find((section) => section.letters?.length)?.letters ?? []) {
      add(ltr.word, ltr.translation);
    }
  }

  return cards.slice(0, 14);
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

export const EMPTY_PROGRESS_STATE: LessonProgressState = {
  completedSections: [],
  studiedWords: [],
  quizAnswers: {},
  gapInputs: {},
  gapSolved: [],
  translationInputs: {},
  translationSolved: [],
  checklistDone: [],
  missionCriteria: [],
  missionText: '',
  matchGameDone: false,
  sentenceGameDone: false,
  lastAnchorId: null,
};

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

    return {
      schema: parsed.schema ?? 'langlab.handbook.v1',
      location: overlay?.location ?? parsed.location ?? '',
      heroImageUrl:
        typeof parsed.heroImageUrl === 'string' && parsed.heroImageUrl.trim().length > 0
          ? parsed.heroImageUrl.trim()
          : null,
      estimatedMinutes: parsed.estimatedMinutes ?? 15,
      xpReward: parsed.xpReward ?? 50,
      objectives: Array.isArray(overlay?.objectives) ? overlay.objectives : (parsed.objectives ?? []),
      sections: Array.isArray(overlay?.sections) && overlay.sections.length > 0 ? overlay.sections : (parsed.sections ?? []),
      practice: overlay?.practice !== undefined ? overlay.practice : (parsed.practice ?? null),
      quiz: Array.isArray(overlay?.quiz) ? overlay.quiz : (parsed.quiz ?? []),
      reviewLists: Array.isArray(overlay?.reviewLists) ? overlay.reviewLists : (parsed.reviewLists ?? []),
      mission: overlay?.mission !== undefined ? overlay.mission : (parsed.mission ?? null),
      localizations: parsed.localizations ?? null,
    };
  } catch {
    return null;
  }
}

export function parseProgressState(raw: string | null | undefined): LessonProgressState {
  if (!raw || raw.trim().length === 0) {
    return { ...EMPTY_PROGRESS_STATE };
  }
  try {
    const parsed = JSON.parse(raw) as Partial<LessonProgressState>;
    return {
      completedSections: Array.isArray(parsed.completedSections) ? parsed.completedSections : [],
      studiedWords: Array.isArray(parsed.studiedWords) ? parsed.studiedWords : [],
      quizAnswers: parsed.quizAnswers && typeof parsed.quizAnswers === 'object' ? parsed.quizAnswers : {},
      gapInputs: parsed.gapInputs && typeof parsed.gapInputs === 'object' ? parsed.gapInputs : {},
      gapSolved: Array.isArray(parsed.gapSolved) ? parsed.gapSolved : [],
      translationInputs: parsed.translationInputs && typeof parsed.translationInputs === 'object' ? parsed.translationInputs : {},
      translationSolved: Array.isArray(parsed.translationSolved) ? parsed.translationSolved : [],
      checklistDone: Array.isArray(parsed.checklistDone) ? parsed.checklistDone : [],
      missionCriteria: Array.isArray(parsed.missionCriteria) ? parsed.missionCriteria : [],
      missionText: typeof parsed.missionText === 'string' ? parsed.missionText : '',
      matchAttempt: parsed.matchAttempt?.answers && typeof parsed.matchAttempt.answers === 'object'
        ? parsed.matchAttempt : undefined,
      sentenceAttempt: parsed.sentenceAttempt?.answers && typeof parsed.sentenceAttempt.answers === 'object'
        ? parsed.sentenceAttempt : undefined,
      matchGameDone: Boolean(parsed.matchGameDone),
      sentenceGameDone: Boolean(parsed.sentenceGameDone),
      lastAnchorId: typeof parsed.lastAnchorId === 'string' && parsed.lastAnchorId.trim().length > 0
        ? parsed.lastAnchorId.trim()
        : null,
    };
  } catch {
    return { ...EMPTY_PROGRESS_STATE };
  }
}

export function normalizeAnswer(value: string): string {
  return value
    .trim()
    .toLowerCase()
    .replace(/[¡¿.,!?;:«»"']/g, '')
    .replace(/\s+/g, ' ');
}
