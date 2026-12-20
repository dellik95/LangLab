import { handbookFlashcards, normalizeAnswer, type HandbookDocument, type HandbookPromptExercise,
  type LessonProgressChangeEvent, type LessonProgressState } from './handbook.models';
import type { SentenceBuilderItem } from '../sentence-builder/ui-sentence-builder';

const PRACTICE_CREDIT_LIMIT = 6;
const MISSION_MIN_LENGTH = 10;
const MAX_PAIRS = 5;
const MAX_SENTENCES = 3;
const MIN_PAIRS = 3;

export function prepareHandbook(hb: HandbookDocument) {
  const flashcards = handbookFlashcards(hb);
  const matchPairs = flashcards.filter(c => c.target.length <= 42 && c.translation.length <= 54)
    .slice(0, MAX_PAIRS).map((c, idx) => ({ id: idx + 1, target: c.target, translation: c.translation }));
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

  for (const tr of hb.practice?.translations ?? []) {
    tryAdd(tr.prompt, tr.solution);
  }

  if (candidates.length < MAX_SENTENCES) {
    for (const card of flashcards) {
      tryAdd(card.translation, card.target);
    }
  }

  const sentences = candidates.slice(0, MAX_SENTENCES);
  const hasPairs = matchPairs.length >= MIN_PAIRS;
  const sectionIds = new Set(hb.sections.map(section => section.id));
  const gaps = hb.practice?.gaps.length ?? 0;
  const translations = hb.practice?.translations.length ?? 0;
  const total = Math.max(1, sectionIds.size + Number(hasPairs) + Number(!!sentences.length) +
    Math.min(gaps, PRACTICE_CREDIT_LIMIT) + Math.min(translations, PRACTICE_CREDIT_LIMIT) +
    hb.quiz.length + Number(!!hb.mission));
  return { hb, flashcards, matchPairs, sentences, hasPairs, sectionIds, gaps, translations, total };
}

export type PreparedHandbook = ReturnType<typeof prepareHandbook>;
export type HandbookAction = { kind: 'complete' } | {
  kind: 'attempt' | 'reset';
  anchor?: string;
  update: (previous: LessonProgressState) => LessonProgressState;
};
export interface HandbookSession { state: LessonProgressState; completed: boolean }

export function score(model: PreparedHandbook, { state, completed }: HandbookSession) {
  const { hb, sectionIds, gaps, translations, total } = model;
  const quiz = { answered: 0, correct: 0, total: hb.quiz.length };
  hb.quiz.forEach((question, i) => {
    const answer = state.quizAnswers[i];
    if (answer === undefined || answer >= question.options.length) return;
    quiz.answered++;
    if (answer === question.answer) quiz.correct++;
  });
  const credit = (items: readonly number[], length: number) =>
    Math.min(PRACTICE_CREDIT_LIMIT, items.filter(i => i < length).length);
  let done = state.completedSections.filter(id => sectionIds.has(id)).length + quiz.answered +
    credit(state.gapSolved, gaps) + credit(state.translationSolved, translations);
  if (model.hasPairs && state.matchGameDone) done++;
  if (model.sentences.length && state.sentenceGameDone) done++;
  if (hb.mission && (state.missionText.trim().length >= MISSION_MIN_LENGTH || state.missionCriteria.length)) done++;
  return { done, total, quiz, percent: completed ? 100 : Math.min(100, Math.round(done / total * 100)) };
}

export function findNextIncompleteExerciseAnchor(
  model: PreparedHandbook,
  state: LessonProgressState,
  afterAnchor?: string | null,
): string | null {
  const { hb } = model;
  const slots: Array<{ anchor: string; done: boolean }> = [];

  if (model.hasPairs) {
    slots.push({ anchor: 'handbook-game-match', done: Boolean(state.matchGameDone) });
  }
  if (model.sentences.length > 0) {
    slots.push({ anchor: 'handbook-game-sentence', done: Boolean(state.sentenceGameDone) });
  }
  if (model.gaps > 0) {
    const solvedGaps = new Set(state.gapSolved);
    for (let i = 0; i < model.gaps; i++) {
      slots.push({ anchor: `handbook-gap-${i}`, done: solvedGaps.has(i) });
    }
  }
  if (model.translations > 0) {
    const solvedTr = new Set(state.translationSolved);
    for (let i = 0; i < model.translations; i++) {
      slots.push({ anchor: `handbook-translation-${i}`, done: solvedTr.has(i) });
    }
  }
  for (let i = 0; i < hb.quiz.length; i++) {
    const answer = state.quizAnswers[i];
    const answered = answer !== undefined && answer < hb.quiz[i].options.length;
    slots.push({ anchor: `handbook-quiz-${i}`, done: answered });
  }
  if (hb.mission) {
    const missionDone = state.missionText.trim().length >= MISSION_MIN_LENGTH || state.missionCriteria.length > 0;
    slots.push({ anchor: 'handbook-mission', done: missionDone });
  }

  if (afterAnchor) {
    const currentIdx = slots.findIndex(slot => slot.anchor === afterAnchor);
    if (currentIdx >= 0) {
      const nextAfter = slots.slice(currentIdx + 1).find(slot => !slot.done);
      if (nextAfter) return nextAfter.anchor;
    } else if (afterAnchor === 'handbook-practice-gaps') {
      const nextGap = slots.find(slot => !slot.done && slot.anchor.startsWith('handbook-gap-'));
      if (nextGap) return nextGap.anchor;
      const firstAfterGaps = slots.find(
        slot => !slot.done && !slot.anchor.startsWith('handbook-game-') && !slot.anchor.startsWith('handbook-gap-'),
      );
      if (firstAfterGaps) return firstAfterGaps.anchor;
    } else if (afterAnchor === 'handbook-practice-translations') {
      const nextTr = slots.find(slot => !slot.done && slot.anchor.startsWith('handbook-translation-'));
      if (nextTr) return nextTr.anchor;
      const firstAfterTr = slots.find(
        slot => !slot.done && (slot.anchor.startsWith('handbook-quiz-') || slot.anchor === 'handbook-mission'),
      );
      if (firstAfterTr) return firstAfterTr.anchor;
    }
  }

  return slots.find(slot => !slot.done)?.anchor ?? null;
}

export function transition(model: PreparedHandbook, previous: HandbookSession, action: HandbookAction) {
  const reset = action.kind === 'reset';
  const next = action.kind === 'complete'
    ? { ...previous.state, completedSections: [...model.sectionIds] } : action.update(previous.state);
  const afterAnchor = action.kind === 'attempt' ? action.anchor : null;
  const nextExerciseAnchor = action.kind === 'complete' ? null : findNextIncompleteExerciseAnchor(model, next, afterAnchor);
  const resolvedAnchor = reset
    ? (action.anchor ?? nextExerciseAnchor)
    : (nextExerciseAnchor ?? (action.kind !== 'complete' ? action.anchor : null));
  const state = resolvedAnchor ? { ...next, lastAnchorId: resolvedAnchor } : next;
  const session = { state, completed: action.kind === 'complete' || (!reset && previous.completed) };
  const percent = score(model, session).percent;
  session.completed ||= !reset && percent === 100;
  const event: LessonProgressChangeEvent = {
    resetTrainer: reset, progressPercent: percent, isCompleted: session.completed,
    stateJson: JSON.stringify(state), lastSectionId: state.lastAnchorId ?? null,
  };
  return { session, event };
}

export function checkAnswers(items: readonly HandbookPromptExercise[], answers: Readonly<Record<string, string>>) {
  const solved: number[] = [];
  const wrong: number[] = [];
  items.forEach((item, index) => {
    const answer = normalizeAnswer(answers[index] ?? '');
    if (!answer) return;
    const correct = [item.solution, ...item.accepted ?? []].some(value => normalizeAnswer(value) === answer);
    (correct ? solved : wrong).push(index);
  });
  return { solved, wrong };
}
