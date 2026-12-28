import type { ExerciseSessionItemDto } from '../../core/practice/practice.models';
import type { OpenAiAnswerDraft } from './renderers/practice-open-ai-renderer';

export interface ReadingQuestionView {
  readonly question: string;
  readonly options: readonly string[];
}

export interface PracticePayloadView {
  readonly options: readonly string[];
  readonly fillSentence: string;
  readonly trueFalseStatement: string;
  readonly translationSource: string;
  readonly matchingLeftItems: readonly string[];
  readonly matchingRightItems: readonly string[];
  readonly conjugationVerb: string;
  readonly conjugationTense: string;
  readonly conjugationPronouns: readonly string[];
  readonly readingPassage: string;
  readonly readingQuestions: readonly ReadingQuestionView[];
  readonly incorrectSentence: string;
  readonly tokens: readonly string[];
  readonly blankCount: number;
}

export interface PracticeAnswerState {
  readonly selectedChoiceIndex: number | null;
  readonly selectedBool: boolean | null;
  readonly fillAnswers: readonly string[];
  readonly translationText: string;
  readonly orderedTokens: readonly string[];
  readonly matchedPairs: Readonly<Record<string, string>>;
  readonly matchingLeftCount: number;
  readonly conjugationAnswers: readonly string[];
  readonly dictationText: string;
  readonly readingQuestionsCount: number;
  readonly readingAnswers: readonly number[];
  readonly errorCorrectionText: string;
  readonly openAiDraft: OpenAiAnswerDraft;
}

const EMPTY_PAYLOAD: PracticePayloadView = {
  options: [],
  fillSentence: '',
  trueFalseStatement: '',
  translationSource: '',
  matchingLeftItems: [],
  matchingRightItems: [],
  conjugationVerb: '',
  conjugationTense: '',
  conjugationPronouns: [],
  readingPassage: '',
  readingQuestions: [],
  incorrectSentence: '',
  tokens: [],
  blankCount: 1,
};

function stringArray(value: unknown): readonly string[] {
  return Array.isArray(value) ? value.map(String) : [];
}

function stringValue(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

export function readPracticePayload(item: ExerciseSessionItemDto | null): PracticePayloadView {
  const payload = item?.prompt.payload;
  if (!payload) return EMPTY_PAYLOAD;

  const rawQuestions = payload['questions'];
  const readingQuestions: ReadingQuestionView[] = Array.isArray(rawQuestions)
    ? rawQuestions.map((q) => {
        const obj = (q ?? {}) as Record<string, unknown>;
        return {
          question: String(obj['question'] ?? ''),
          options: stringArray(obj['options']),
        };
      })
    : [];

  return {
    options: stringArray(payload['options']),
    fillSentence: stringValue(payload['sentence']),
    trueFalseStatement: stringValue(payload['statement']),
    translationSource: stringValue(payload['sourceText']),
    matchingLeftItems: stringArray(payload['leftItems']),
    matchingRightItems: stringArray(payload['rightItems']),
    conjugationVerb: stringValue(payload['verb']),
    conjugationTense: stringValue(payload['tense']),
    conjugationPronouns: stringArray(payload['pronouns']),
    readingPassage: stringValue(payload['passage']),
    readingQuestions,
    incorrectSentence: stringValue(payload['incorrectSentence']),
    tokens: stringArray(payload['tokens']),
    blankCount: Math.max(1, Number(payload['blankCount'] ?? 1)),
  };
}

export function hasSubmittableAnswer(
  type: ExerciseSessionItemDto['prompt']['type'],
  state: PracticeAnswerState,
): boolean {
  switch (type) {
    case 'MultipleChoice':
      return state.selectedChoiceIndex !== null;
    case 'TrueFalse':
      return state.selectedBool !== null;
    case 'FillInBlank':
      return state.fillAnswers.some((a) => a.trim().length > 0);
    case 'Translation':
      return state.translationText.trim().length > 0;
    case 'WordOrder':
      return state.orderedTokens.length > 0;
    case 'Matching':
      return Object.keys(state.matchedPairs).length === state.matchingLeftCount;
    case 'Conjugation':
      return state.conjugationAnswers.some((a) => a.trim().length > 0);
    case 'Dictation':
      return state.dictationText.trim().length > 0;
    case 'ReadingComprehension':
      return (
        state.readingQuestionsCount > 0 && state.readingAnswers.every((idx) => idx >= 0)
      );
    case 'ErrorCorrection':
      return state.errorCorrectionText.trim().length > 0;
    case 'FreeWriting':
    case 'RoleplayPrompt':
      return state.openAiDraft.text.trim().length >= 3;
    case 'SpokenResponse':
      return (
        Boolean(state.openAiDraft.audioBase64) || state.openAiDraft.text.trim().length > 0
      );
    default:
      return false;
  }
}

export function parseSavedOpenAiDraft(draftAnswerJson: string | null | undefined): OpenAiAnswerDraft {
  let text = '';
  let consentGranted = false;
  if (draftAnswerJson) {
    try {
      const parsed = JSON.parse(draftAnswerJson) as Record<string, unknown>;
      if (typeof parsed['text'] === 'string') text = parsed['text'];
      if (typeof parsed['transcript'] === 'string' && !text) text = parsed['transcript'];
      if (typeof parsed['consentGranted'] === 'boolean') consentGranted = parsed['consentGranted'];
    } catch {
      // Ignore malformed saved draft JSON.
    }
  }
  return { text, audioBase64: null, audioContentType: null, consentGranted };
}

export function resolveSpeakablePromptText(
  item: ExerciseSessionItemDto | null,
  payload: PracticePayloadView,
): string | null {
  if (!item) return null;
  switch (item.prompt.type) {
    case 'FillInBlank':
      return payload.fillSentence.replace(/___/g, '...');
    case 'Translation':
      return item.prompt.direction === 'TargetToInstruction' ? payload.translationSource : null;
    default:
      return null;
  }
}
