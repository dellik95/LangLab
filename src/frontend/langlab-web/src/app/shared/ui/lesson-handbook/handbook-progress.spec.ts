import { parseProgressState } from './handbook.models';
import { checkAnswers, findNextIncompleteExerciseAnchor, prepareHandbook, transition } from './handbook-progress';

describe('handbook compatibility', () => {
  it('restores legacy, incomplete and malformed snapshots without granting duplicate credit', () => {
    const old = parseProgressState('{"completedSections":["a","a"],"gapInputs":{"0":"hola"},"gapSolved":[0,0],"matchGameDone":true}');
    expect(old.completedSections).toEqual(['a']);
    expect(old.gapSolved).toEqual([0]);
    expect(old.gapInputs[0]).toBe('hola');
    expect(old.matchGameDone).toBe(true);
    expect(old.translationInputs).toEqual({});
    expect(parseProgressState('{"matchGameDone":"false","translationSolved":[null,-1]}')).toMatchObject({
      matchGameDone: false, translationSolved: [],
    });
    expect(parseProgressState('{')).toEqual(parseProgressState(null));
  });

  it('retains failed attempts across re-entry and reopens the lesson on reset', () => {
    const prepared = prepareHandbook({
      schema: 'v1', location: '', estimatedMinutes: 1, xpReward: 1, objectives: [], quiz: [], reviewLists: [],
      sections: [{ id: 'a', title: '', label: '', description: '', blocks: [] }],
    });
    const initial = parseProgressState('{"matchAttempt":{"round":1,"answers":{"1":2}}}');
    const complete = transition(prepared, { state: initial, completed: false }, { kind: 'complete' });
    const restored = parseProgressState(complete.event.stateJson);
    expect(restored.matchAttempt?.answers[1]).toBe(2);
    const reset = transition(prepared, { state: restored, completed: true }, {
      kind: 'reset', update: state => ({ ...state, matchAttempt: undefined }), anchor: 'handbook-games',
    });
    expect(reset.event).toMatchObject({ resetTrainer: true, isCompleted: false, lastSectionId: 'handbook-games' });
    expect(restored.matchAttempt).toBeDefined();
  });

  it('checks a whole exercise including alternatives, blanks and corrections', () => {
    const items = [{ prompt: '1', solution: 'Hola', accepted: ['Buenas'] }, { prompt: '2', solution: 'Tal' },
      { prompt: '3', solution: 'Bien' }];
    expect(checkAnswers(items, { 0: '¡BUENAS!', 1: 'bad' })).toEqual({ solved: [0], wrong: [1] });
    expect(checkAnswers(items, { 0: 'hola', 1: 'Tal', 2: 'bien' }).solved).toEqual([0, 1, 2]);
  });

  it('anchors progress to the first incomplete exercise in exact sequence', () => {
    const prepared = prepareHandbook({
      schema: 'v1',
      location: 'Madrid',
      estimatedMinutes: 10,
      xpReward: 50,
      objectives: [],
      sections: [
        {
          id: 's1',
          title: 'Theory',
          label: 'Theory',
          description: '',
          blocks: [
            {
              title: 'B1',
              notes: ['Note'],
              examples: [
                { target: 'Hola buenos días', translation: 'Hello good morning' },
                { target: 'Me llamo Ana', translation: 'My name is Ana' },
                { target: 'Soy de Ucrania', translation: 'I am from Ukraine' },
                { target: 'Hasta luego amigo', translation: 'See you later friend' },
              ],
            },
          ],
        },
      ],
      practice: {
        words: [],
        gaps: [
          { prompt: '___ de Ucrania.', solution: 'Soy' },
          { prompt: '___ Carlos.', solution: 'Eres' },
        ],
        translations: [{ prompt: 'Hello', solution: 'Hola' }],
      },
      quiz: [{ prompt: 'Q1', options: ['a', 'b'], answer: 0, why: 'Because' }],
      reviewLists: [],
      mission: { title: 'M1', prompt: 'Write', criteria: ['One'] },
    });

    const empty = parseProgressState(null);
    expect(findNextIncompleteExerciseAnchor(prepared, empty)).toBe('handbook-game-match');

    const afterMatch = { ...empty, matchGameDone: true };
    expect(findNextIncompleteExerciseAnchor(prepared, afterMatch)).toBe('handbook-game-sentence');

    const afterGames = { ...afterMatch, sentenceGameDone: true };
    expect(findNextIncompleteExerciseAnchor(prepared, afterGames)).toBe('handbook-gap-0');

    const afterGap0 = transition(prepared, { state: afterGames, completed: false }, {
      kind: 'attempt',
      update: s => ({ ...s, gapSolved: [0] }),
    });
    expect(afterGap0.event.lastSectionId).toBe('handbook-gap-1');

    const afterGaps = { ...afterGap0.session.state, gapSolved: [0, 1] };
    expect(findNextIncompleteExerciseAnchor(prepared, afterGaps)).toBe('handbook-translation-0');

    const afterPractice = { ...afterGaps, translationSolved: [0] };
    expect(findNextIncompleteExerciseAnchor(prepared, afterPractice)).toBe('handbook-quiz-0');

    const afterQuiz = { ...afterPractice, quizAnswers: { 0: 0 } };
    expect(findNextIncompleteExerciseAnchor(prepared, afterQuiz)).toBe('handbook-mission');

    const allDone = { ...afterQuiz, missionText: 'Hola, soy de Ucrania.' };
    expect(findNextIncompleteExerciseAnchor(prepared, allDone)).toBeNull();
  });

  it('tracks true-false, categorize, and listening blocks and always anchors to the first incomplete task', () => {
    const prepared = prepareHandbook({
      schema: 'langlab.lesson.v2',
      location: 'Sevilla',
      estimatedMinutes: 10,
      xpReward: 50,
      objectives: [],
      quiz: [],
      reviewLists: [],
      sections: [
        {
          id: 's1',
          title: 'Tasks',
          label: '01',
          description: '',
          blocks: [
            {
              id: 'b-tf',
              kind: 'true-false',
              title: 'TF',
              notes: [],
              trueFalse: [
                { statement: 'Hola means hello', isTrue: true },
                { statement: 'Adiós means hello', isTrue: false },
              ],
            },
            {
              id: 'b-cat',
              kind: 'categorize',
              title: 'Sort',
              notes: [],
              categorize: {
                categories: ['Greetings', 'Farewells'],
                items: [{ text: 'Hola', categoryIndex: 0 }],
              },
            },
            {
              id: 'b-listen',
              kind: 'listening',
              title: 'Listen',
              notes: [],
              listening: {
                transcript: 'Buenos días',
                questions: [{ prompt: 'Time of day?', options: ['Morning', 'Night'], answer: 0, why: 'Buenos días' }],
              },
            },
          ],
        },
      ],
    });

    const empty = parseProgressState(null);
    expect(findNextIncompleteExerciseAnchor(prepared, empty)).toBe('handbook-tf-0');

    // Completing a later task (listening) must STILL anchor resume to the FIRST incomplete task (handbook-tf-0)
    const afterListeningFirst = transition(prepared, { state: empty, completed: false }, {
      kind: 'attempt',
      anchor: 'handbook-listening-0',
      update: (s) => ({ ...s, listeningAnswers: { 0: 0 } }),
    });
    expect(afterListeningFirst.event.lastSectionId).toBe('handbook-tf-0');

    const afterTf = { ...afterListeningFirst.session.state, trueFalseAnswers: { 0: true, 1: false } };
    expect(findNextIncompleteExerciseAnchor(prepared, afterTf)).toBe('handbook-categorize-0');

    const afterCat = { ...afterTf, categorizeSolved: [0] };
    expect(findNextIncompleteExerciseAnchor(prepared, afterCat)).toBeNull();
  });
});
