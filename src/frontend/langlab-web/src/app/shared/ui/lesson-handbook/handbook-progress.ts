import {
  detectBlockKind,
  handbookFlashcards,
  normalizeAnswer,
  normalizeHandbookDocument,
  type HandbookDocument,
  type HandbookMission,
  type HandbookPromptExercise,
  type HandbookQuizQuestion,
  type HandbookTrueFalseItem,
  type LessonProgressChangeEvent,
  type LessonProgressState,
} from './handbook.models';
import type { SentenceBuilderItem } from '../sentence-builder/ui-sentence-builder';

const PRACTICE_CREDIT_LIMIT = 6;
const MISSION_MIN_LENGTH = 10;
const MAX_PAIRS = 5;
const MAX_SENTENCES = 3;
const MIN_PAIRS = 3;

export interface BlockExerciseOffsets {
  readonly gapOffset: number;
  readonly translationOffset: number;
  readonly quizOffset: number;
  readonly trueFalseOffset: number;
  readonly categorizeIndex: number;
  readonly listeningOffset: number;
  readonly reviewListIndex: number;
  readonly missionCriteriaOffset: number;
}

export function prepareHandbook(rawHb: HandbookDocument) {
  const hb = normalizeHandbookDocument(rawHb);
  const flashcards = handbookFlashcards(hb);
  const matchPairs = flashcards
    .filter((c) => c.target.length <= 42 && c.translation.length <= 54)
    .slice(0, MAX_PAIRS)
    .map((c, idx) => ({ id: idx + 1, target: c.target, translation: c.translation }));

  const candidates: SentenceBuilderItem[] = [];
  const seen = new Set<string>();
  const tryAdd = (prompt: string, sentence: string) => {
    const words = sentence.trim().split(/\s+/).filter((w) => w.length > 0);
    if (words.length < 3 || words.length > 7 || !prompt.trim()) return;
    const key = sentence.toLowerCase();
    if (seen.has(key)) return;
    seen.add(key);
    candidates.push({ prompt: prompt.trim(), sentence: sentence.trim() });
  };

  const blockOffsets = new Map<string, BlockExerciseOffsets>();
  const allGaps: HandbookPromptExercise[] = [];
  const allTranslations: HandbookPromptExercise[] = [];
  const allQuiz: HandbookQuizQuestion[] = [];
  const allTrueFalse: HandbookTrueFalseItem[] = [];
  const allListeningQuestions: HandbookQuizQuestion[] = [];
  const allMissions: HandbookMission[] = [];
  let categorizeCount = 0;
  let reviewListCount = 0;
  let missionCriteriaCount = 0;
  let hasGamesBlock = false;
  let gamesAllowMatch = true;
  let gamesAllowSentence = true;

  for (const sec of hb.sections) {
    for (const blk of sec.blocks) {
      if (blk.behavior?.hiddenInStudentView) continue;
      const id = blk.id ?? '';
      const kind = detectBlockKind(blk);
      blockOffsets.set(id, {
        gapOffset: allGaps.length,
        translationOffset: allTranslations.length,
        quizOffset: allQuiz.length,
        trueFalseOffset: allTrueFalse.length,
        categorizeIndex: categorizeCount,
        listeningOffset: allListeningQuestions.length,
        reviewListIndex: reviewListCount,
        missionCriteriaOffset: missionCriteriaCount,
      });

      if (kind === 'games') {
        hasGamesBlock = true;
        gamesAllowMatch = blk.games?.showWordMatch !== false;
        gamesAllowSentence = blk.games?.showSentenceBuilder !== false;
      } else if (kind === 'practice' && blk.practice) {
        allGaps.push(...(blk.practice.gaps ?? []));
        allTranslations.push(...(blk.practice.translations ?? []));
        for (const tr of blk.practice.translations ?? []) {
          tryAdd(tr.prompt, tr.solution);
        }
      } else if (kind === 'quiz' && blk.quiz) {
        allQuiz.push(...blk.quiz);
      } else if (kind === 'true-false' && blk.trueFalse) {
        allTrueFalse.push(...blk.trueFalse);
      } else if (kind === 'categorize' && blk.categorize && blk.categorize.items.length > 0) {
        categorizeCount++;
      } else if (kind === 'listening' && blk.listening?.questions) {
        allListeningQuestions.push(...blk.listening.questions);
      } else if (kind === 'review-list' && blk.reviewList) {
        reviewListCount++;
      } else if (kind === 'mission' && blk.mission) {
        allMissions.push(blk.mission);
        missionCriteriaCount += blk.mission.criteria.length;
      }
    }
  }

  if (candidates.length < MAX_SENTENCES) {
    for (const card of flashcards) {
      tryAdd(card.translation, card.target);
    }
  }

  const sentences = hasGamesBlock && gamesAllowSentence ? candidates.slice(0, MAX_SENTENCES) : [];
  const hasPairs = hasGamesBlock && gamesAllowMatch && matchPairs.length >= MIN_PAIRS;
  const sectionIds = new Set(
    hb.sections
      .filter((section) => section.layout?.surface !== 'flat' || section.title.trim().length > 0)
      .map((section) => section.id),
  );
  const gaps = allGaps.length;
  const translations = allTranslations.length;
  const hasMission = allMissions.length > 0;
  const total = Math.max(
    1,
    sectionIds.size +
      Number(hasPairs) +
      Number(!!sentences.length) +
      Math.min(gaps, PRACTICE_CREDIT_LIMIT) +
      Math.min(translations, PRACTICE_CREDIT_LIMIT) +
      allQuiz.length +
      allTrueFalse.length +
      categorizeCount +
      allListeningQuestions.length +
      Number(hasMission),
  );

  return {
    hb,
    flashcards,
    matchPairs,
    sentences,
    hasPairs,
    sectionIds,
    gaps,
    translations,
    quiz: allQuiz,
    trueFalse: allTrueFalse,
    categorizeCount,
    listeningQuestions: allListeningQuestions,
    hasMission,
    blockOffsets,
    total,
  };
}

export type PreparedHandbook = ReturnType<typeof prepareHandbook>;
export type HandbookAction =
  | { kind: 'complete' }
  | {
      kind: 'attempt' | 'reset';
      anchor?: string;
      update: (previous: LessonProgressState) => LessonProgressState;
    };
export interface HandbookSession {
  state: LessonProgressState;
  completed: boolean;
}

export function score(model: PreparedHandbook, { state, completed }: HandbookSession) {
  const {
    sectionIds,
    gaps,
    translations,
    quiz: allQuiz,
    trueFalse,
    categorizeCount,
    listeningQuestions,
    hasMission,
    total,
  } = model;
  const quiz = { answered: 0, correct: 0, total: allQuiz.length };
  allQuiz.forEach((question, i) => {
    const answer = state.quizAnswers[i];
    if (answer === undefined || answer >= question.options.length) return;
    quiz.answered++;
    if (answer === question.answer) quiz.correct++;
  });
  let trueFalseAnswered = 0;
  trueFalse.forEach((_, i) => {
    if (state.trueFalseAnswers[i] !== undefined) trueFalseAnswered++;
  });
  const categorizeDone = state.categorizeSolved.filter((i) => i < categorizeCount).length;
  let listeningAnswered = 0;
  listeningQuestions.forEach((question, i) => {
    const answer = state.listeningAnswers[i];
    if (answer !== undefined && answer < question.options.length) listeningAnswered++;
  });
  const credit = (items: readonly number[], length: number) =>
    Math.min(PRACTICE_CREDIT_LIMIT, items.filter((i) => i < length).length);
  let done =
    state.completedSections.filter((id) => sectionIds.has(id)).length +
    quiz.answered +
    trueFalseAnswered +
    categorizeDone +
    listeningAnswered +
    credit(state.gapSolved, gaps) +
    credit(state.translationSolved, translations);
  if (model.hasPairs && state.matchGameDone) done++;
  if (model.sentences.length && state.sentenceGameDone) done++;
  if (hasMission && (state.missionText.trim().length >= MISSION_MIN_LENGTH || state.missionCriteria.length))
    done++;
  return {
    done,
    total,
    quiz,
    percent: completed ? 100 : Math.min(100, Math.round((done / total) * 100)),
  };
}

export function findNextIncompleteExerciseAnchor(
  model: PreparedHandbook,
  state: LessonProgressState,
  afterAnchor?: string | null,
): string | null {
  const slots: Array<{ anchor: string; done: boolean }> = [];
  const solvedGaps = new Set(state.gapSolved);
  const solvedTr = new Set(state.translationSolved);
  const solvedCategorize = new Set(state.categorizeSolved);
  let missionAdded = false;

  // Walk blocks in exact page order so "first incomplete task" always follows the Canvas layout.
  for (const sec of model.hb.sections) {
    for (const blk of sec.blocks) {
      if (blk.behavior?.hiddenInStudentView) continue;
      const kind = detectBlockKind(blk);
      const offsets = model.blockOffsets.get(blk.id ?? '');
      if (kind === 'games') {
        if (model.hasPairs) {
          slots.push({ anchor: 'handbook-game-match', done: Boolean(state.matchGameDone) });
        }
        if (model.sentences.length > 0) {
          slots.push({ anchor: 'handbook-game-sentence', done: Boolean(state.sentenceGameDone) });
        }
      } else if (kind === 'practice' && blk.practice && offsets) {
        for (let i = 0; i < (blk.practice.gaps?.length ?? 0); i++) {
          const idx = offsets.gapOffset + i;
          slots.push({ anchor: `handbook-gap-${idx}`, done: solvedGaps.has(idx) });
        }
        for (let i = 0; i < (blk.practice.translations?.length ?? 0); i++) {
          const idx = offsets.translationOffset + i;
          slots.push({ anchor: `handbook-translation-${idx}`, done: solvedTr.has(idx) });
        }
      } else if (kind === 'quiz' && blk.quiz && offsets) {
        for (let i = 0; i < blk.quiz.length; i++) {
          const idx = offsets.quizOffset + i;
          const answer = state.quizAnswers[idx];
          const answered = answer !== undefined && answer < blk.quiz[i].options.length;
          slots.push({ anchor: `handbook-quiz-${idx}`, done: answered });
        }
      } else if (kind === 'true-false' && blk.trueFalse && offsets) {
        for (let i = 0; i < blk.trueFalse.length; i++) {
          const idx = offsets.trueFalseOffset + i;
          slots.push({ anchor: `handbook-tf-${idx}`, done: state.trueFalseAnswers[idx] !== undefined });
        }
      } else if (kind === 'categorize' && blk.categorize && blk.categorize.items.length > 0 && offsets) {
        slots.push({
          anchor: `handbook-categorize-${offsets.categorizeIndex}`,
          done: solvedCategorize.has(offsets.categorizeIndex),
        });
      } else if (kind === 'listening' && blk.listening?.questions && offsets) {
        for (let i = 0; i < blk.listening.questions.length; i++) {
          const idx = offsets.listeningOffset + i;
          const answer = state.listeningAnswers[idx];
          const answered = answer !== undefined && answer < blk.listening.questions[i].options.length;
          slots.push({ anchor: `handbook-listening-${idx}`, done: answered });
        }
      } else if (kind === 'mission' && blk.mission && !missionAdded) {
        missionAdded = true;
        const missionDone =
          state.missionText.trim().length >= MISSION_MIN_LENGTH || state.missionCriteria.length > 0;
        slots.push({ anchor: 'handbook-mission', done: missionDone });
      }
    }
  }

  if (afterAnchor) {
    const currentIdx = slots.findIndex((slot) => slot.anchor === afterAnchor);
    if (currentIdx >= 0) {
      const nextAfter = slots.slice(currentIdx + 1).find((slot) => !slot.done);
      if (nextAfter) return nextAfter.anchor;
    } else if (afterAnchor === 'handbook-practice-gaps') {
      const nextGap = slots.find((slot) => !slot.done && slot.anchor.startsWith('handbook-gap-'));
      if (nextGap) return nextGap.anchor;
      const firstAfterGaps = slots.find(
        (slot) =>
          !slot.done && !slot.anchor.startsWith('handbook-game-') && !slot.anchor.startsWith('handbook-gap-'),
      );
      if (firstAfterGaps) return firstAfterGaps.anchor;
    } else if (afterAnchor === 'handbook-practice-translations') {
      const nextTr = slots.find((slot) => !slot.done && slot.anchor.startsWith('handbook-translation-'));
      if (nextTr) return nextTr.anchor;
      const firstAfterTr = slots.find(
        (slot) => !slot.done && (slot.anchor.startsWith('handbook-quiz-') || slot.anchor === 'handbook-mission'),
      );
      if (firstAfterTr) return firstAfterTr.anchor;
    }
  }

  return slots.find((slot) => !slot.done)?.anchor ?? null;
}

export function transition(model: PreparedHandbook, previous: HandbookSession, action: HandbookAction) {
  const reset = action.kind === 'reset';
  const next =
    action.kind === 'complete'
      ? { ...previous.state, completedSections: [...model.sectionIds] }
      : action.update(previous.state);
  // Always anchor saved progress to the FIRST incomplete task in page order.
  const firstIncompleteAnchor =
    action.kind === 'complete' ? null : findNextIncompleteExerciseAnchor(model, next);
  const resolvedAnchor = reset
    ? (action.anchor ?? firstIncompleteAnchor)
    : (firstIncompleteAnchor ?? (action.kind !== 'complete' ? action.anchor : null));
  const state = resolvedAnchor ? { ...next, lastAnchorId: resolvedAnchor } : next;
  const session = { state, completed: action.kind === 'complete' || (!reset && previous.completed) };
  const percent = score(model, session).percent;
  session.completed ||= !reset && percent === 100;
  const event: LessonProgressChangeEvent = {
    resetTrainer: reset,
    progressPercent: percent,
    isCompleted: session.completed,
    stateJson: JSON.stringify(state),
    lastSectionId: state.lastAnchorId ?? null,
  };
  return { session, event };
}

export function checkAnswers(
  items: readonly HandbookPromptExercise[],
  answers: Readonly<Record<string, string>>,
  offset = 0,
) {
  const solved: number[] = [];
  const wrong: number[] = [];
  items.forEach((item, index) => {
    const globalIndex = offset + index;
    const answer = normalizeAnswer(answers[globalIndex] ?? '');
    if (!answer) return;
    const correct = [item.solution, ...(item.accepted ?? [])].some(
      (value) => normalizeAnswer(value) === answer,
    );
    (correct ? solved : wrong).push(globalIndex);
  });
  return { solved, wrong };
}
