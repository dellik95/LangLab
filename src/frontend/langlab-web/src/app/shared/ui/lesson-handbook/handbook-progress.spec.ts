import { parseProgressState } from './handbook.models';
import { checkAnswers, prepareHandbook, transition } from './handbook-progress';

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
});
