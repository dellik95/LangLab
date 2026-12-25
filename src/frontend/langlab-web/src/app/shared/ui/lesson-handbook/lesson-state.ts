import type { LessonProgressState } from './handbook.models';

const text = (value: unknown): value is string => typeof value === 'string';
const bool = (value: unknown): value is boolean => typeof value === 'boolean';
const index = (value: unknown): value is number => typeof value === 'number' && Number.isSafeInteger(value) && value >= 0;
const uniqueStrings = (value: unknown) => Array.isArray(value) ? [...new Set(value.filter(text))] : [];
const uniqueIndices = (value: unknown) => Array.isArray(value) ? [...new Set(value.filter(index))] : [];
function fields<T>(value: unknown, accept: (v: unknown) => v is T): Record<string, T> {
  const values: Record<string, T> = {};
  if (value && typeof value === 'object') {
    for (const [key, item] of Object.entries(value)) {
      if (/^\d+$/.test(key) && accept(item)) values[key] = item;
    }
  }
  return values;
}

export const EMPTY_PROGRESS_STATE: LessonProgressState = {
  completedSections: [],
  studiedWords: [],
  quizAnswers: {},
  gapInputs: {},
  gapSolved: [],
  translationInputs: {},
  translationSolved: [],
  trueFalseAnswers: {},
  categorizeSolved: [],
  listeningAnswers: {},
  checklistDone: [],
  missionCriteria: [],
  missionText: '',
  matchGameDone: false,
  sentenceGameDone: false,
  lastAnchorId: null,
};

export function parseProgressState(raw: string | null | undefined): LessonProgressState {
  if (!raw || raw.trim().length === 0) {
    return { ...EMPTY_PROGRESS_STATE };
  }
  try {
    const parsed = JSON.parse(raw) as Partial<LessonProgressState>;
    return {
      completedSections: uniqueStrings(parsed.completedSections),
      studiedWords: uniqueStrings(parsed.studiedWords),
      quizAnswers: fields(parsed.quizAnswers, index),
      gapInputs: fields(parsed.gapInputs, text),
      gapSolved: uniqueIndices(parsed.gapSolved),
      translationInputs: fields(parsed.translationInputs, text),
      translationSolved: uniqueIndices(parsed.translationSolved),
      trueFalseAnswers: fields(parsed.trueFalseAnswers, bool),
      categorizeSolved: uniqueIndices(parsed.categorizeSolved),
      listeningAnswers: fields(parsed.listeningAnswers, index),
      checklistDone: uniqueStrings(parsed.checklistDone),
      missionCriteria: uniqueIndices(parsed.missionCriteria),
      missionText: typeof parsed.missionText === 'string' ? parsed.missionText : '',
      matchAttempt: index(parsed.matchAttempt?.round) && parsed.matchAttempt?.answers && typeof parsed.matchAttempt.answers === 'object'
        ? parsed.matchAttempt : undefined,
      sentenceAttempt: index(parsed.sentenceAttempt?.index) && parsed.sentenceAttempt?.answers && typeof parsed.sentenceAttempt.answers === 'object'
        ? parsed.sentenceAttempt : undefined,
      matchGameDone: parsed.matchGameDone === true,
      sentenceGameDone: parsed.sentenceGameDone === true,
      lastAnchorId: typeof parsed.lastAnchorId === 'string' && parsed.lastAnchorId.trim().length > 0
        ? parsed.lastAnchorId.trim()
        : null,
    };
  } catch {
    return { ...EMPTY_PROGRESS_STATE };
  }
}
