import { describe, expect, it } from 'vitest';
import type { ExerciseSessionItemDto } from '../../core/practice/practice.models';
import {
  hasSubmittableAnswer,
  parseSavedOpenAiDraft,
  readPracticePayload,
  resolveSpeakablePromptText,
} from './practice-payload';

const baseState = {
  selectedChoiceIndex: null,
  selectedBool: null,
  fillAnswers: [''],
  translationText: '',
  orderedTokens: [],
  matchedPairs: {},
  matchingLeftCount: 2,
  conjugationAnswers: [''],
  dictationText: '',
  readingQuestionsCount: 2,
  readingAnswers: [-1, -1],
  errorCorrectionText: '',
  openAiDraft: { text: '', audioBase64: null, audioContentType: null, consentGranted: false },
};

describe('practice-payload helpers', () => {
  it('parses payload fields safely with defaults', () => {
    const item = {
      prompt: {
        type: 'FillInBlank',
        direction: 'TargetToInstruction',
        payload: {
          sentence: 'Yo ___ en Madrid.',
          blankCount: 2,
          options: ['soy', 'estoy'],
          questions: [{ question: 'Q1', options: ['A', 'B'] }],
        },
      },
    } as unknown as ExerciseSessionItemDto;

    const view = readPracticePayload(item);
    expect(view.fillSentence).toBe('Yo ___ en Madrid.');
    expect(view.blankCount).toBe(2);
    expect(view.options).toEqual(['soy', 'estoy']);
    expect(view.readingQuestions).toEqual([{ question: 'Q1', options: ['A', 'B'] }]);
    expect(resolveSpeakablePromptText(item, view)).toBe('Yo ... en Madrid.');
  });

  it('validates submittable state across exercise types', () => {
    expect(hasSubmittableAnswer('MultipleChoice', baseState)).toBe(false);
    expect(hasSubmittableAnswer('MultipleChoice', { ...baseState, selectedChoiceIndex: 1 })).toBe(true);
    expect(hasSubmittableAnswer('Matching', { ...baseState, matchedPairs: { a: '1' } })).toBe(false);
    expect(hasSubmittableAnswer('Matching', { ...baseState, matchedPairs: { a: '1', b: '2' } })).toBe(true);
    expect(hasSubmittableAnswer('FreeWriting', { ...baseState, openAiDraft: { ...baseState.openAiDraft, text: 'hi' } })).toBe(false);
    expect(hasSubmittableAnswer('FreeWriting', { ...baseState, openAiDraft: { ...baseState.openAiDraft, text: 'Hola!' } })).toBe(true);
  });

  it('restores valid saved OpenAI drafts and ignores malformed JSON', () => {
    expect(parseSavedOpenAiDraft('{"transcript":"Buenos días","consentGranted":true}')).toEqual({
      text: 'Buenos días',
      audioBase64: null,
      audioContentType: null,
      consentGranted: true,
    });
    expect(parseSavedOpenAiDraft('{bad')).toEqual({
      text: '',
      audioBase64: null,
      audioContentType: null,
      consentGranted: false,
    });
  });
});
