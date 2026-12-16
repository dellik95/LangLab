import { newActionId } from '../../core/api/action-id';
import type {
  ExerciseSessionDto, ExerciseSessionItemDto, SkipSessionItemResponse,
  SubmitSessionAnswerRequest, SubmitSessionAnswerResponse,
} from '../../core/practice/practice.models';
import type { OpenAiAnswerDraft } from './renderers/practice-open-ai-renderer';

export interface AnswerDraft {
  selectedChoiceIndex: number | null;
  selectedBool: boolean | null;
  fillAnswers: string[];
  translationText: string;
  orderedTokens: string[];
  matchedPairs: Record<string, string>;
  conjugationAnswers: string[];
  dictationText: string;
  readingAnswers: number[];
  errorCorrectionText: string;
  openAiDraft: OpenAiAnswerDraft;
}

export function buildAnswerPayload(item: ExerciseSessionItemDto, draft: AnswerDraft): unknown {
  switch (item.prompt.type) {
    case 'MultipleChoice':
      return { selectedIndex: draft.selectedChoiceIndex };
    case 'TrueFalse':
      return { value: draft.selectedBool };
    case 'FillInBlank':
      return { answers: draft.fillAnswers };
    case 'Translation':
      return { text: draft.translationText };
    case 'WordOrder':
      return { orderedTokens: draft.orderedTokens };
    case 'Matching':
      return {
        pairs: Object.entries(draft.matchedPairs).map(([left, right]) => ({ left, right })),
      };
    case 'Conjugation':
      return { answers: draft.conjugationAnswers };
    case 'Dictation':
      return { text: draft.dictationText };
    case 'ReadingComprehension':
      return { answers: draft.readingAnswers };
    case 'ErrorCorrection':
      return { correctedText: draft.errorCorrectionText };
    case 'FreeWriting':
    case 'RoleplayPrompt':
      return { text: draft.openAiDraft.text };
    case 'SpokenResponse':
      return {
        transcript: draft.openAiDraft.text,
        audioBase64: draft.openAiDraft.audioBase64,
        audioContentType: draft.openAiDraft.audioContentType,
        consentGranted: draft.openAiDraft.consentGranted,
      };
  }
}

export function submission(item: ExerciseSessionItemDto, draft: AnswerDraft, usedHint: boolean): SubmitSessionAnswerRequest {
  return { sessionItemId: item.sessionItemId, requestId: newActionId(), answer: buildAnswerPayload(item, draft), usedHint };
}

export function applyResult(session: ExerciseSessionDto, result: SubmitSessionAnswerResponse | SkipSessionItemResponse) {
  if (result.sessionId !== session.sessionId || !session.items.some(item => item.sessionItemId === result.sessionItemId)) {
    return session;
  }
  const grade = 'grade' in result ? result.grade : null;
  const items = session.items.map(item => item.sessionItemId !== result.sessionItemId ? item : {
    ...item, isAnswered: grade?.gradeStatus !== 'ProviderUnavailable', isSkipped: !grade,
    isCorrect: grade?.isCorrect ?? false, score: grade?.score ?? 0,
    usedHint: grade?.usedHint ?? item.usedHint, accentWarning: grade?.accentWarning ?? false,
    gradeStatus: grade ? grade.gradeStatus ?? 'Graded' : 'Skipped', lastFeedback: grade,
  });
  const correctItems = items.filter(item => item.isAnswered && item.isCorrect).length;
  return { ...session, items, answeredItems: result.answeredItems, totalItems: result.totalItems,
    correctItems, errorCount: result.answeredItems - correctItems, currentItemIndex: result.nextItemIndex };
}
