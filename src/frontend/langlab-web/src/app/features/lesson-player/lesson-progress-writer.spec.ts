import { HttpErrorResponse } from '@angular/common/http';
import { LessonAttempt, canQueue } from './lesson-progress-writer';
import { LessonActivity } from './lesson-viewport';

const owner = { userId: 'u', lessonId: 'a', session: 1 };
const edit = { progressPercent: 50, stateJson: '{"gapInputs":{"0":"a"}}', isCompleted: false };

describe('lesson writes', () => {
  it('flushes on route leave and combines debounce time only once', async () => {
    const save = vi.fn(async () => 'saved' as const);
    const attempt = new LessonAttempt(owner, null, () => 'now', save);
    attempt.change(edit, 2);
    attempt.change({ ...edit, stateJson: 'last' }, 3);
    expect(save).not.toHaveBeenCalled();
    attempt.leave(1, 'handbook-practice');
    await attempt.flush();
    expect(save).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({
      stateJson: 'last', activeDurationSec: 6, lastSectionId: 'handbook-practice',
    }));
    expect(attempt.status()).toBe('saved');
  });

  it('serializes completion, reset and the new generation even while the first write is blocked', async () => {
    let release!: () => void;
    const gate = new Promise<void>(resolve => { release = resolve; });
    const calls: { eventId: string; expectedGeneration: string; activeDurationSec: number }[] = [];
    const attempt = new LessonAttempt(owner, null, () => 'now', async payload => {
      calls.push(payload);
      await gate;
      return 'saved';
    });
    attempt.change({ ...edit, isCompleted: true }, 3);
    attempt.change({ ...edit, resetTrainer: true }, 1);
    attempt.change(edit, 2);
    expect(calls).toHaveLength(1);
    release();
    await attempt.flush();
    expect(calls.map(c => c.activeDurationSec)).toEqual([3, 1, 2]);
    expect(calls[2].expectedGeneration).toBe(calls[1].eventId);
  });

  it('retains the request after a failed save and distinguishes queueing from success', async () => {
    const save = vi.fn(async () => 'queued' as const).mockRejectedValueOnce(new Error('no access'));
    const attempt = new LessonAttempt(owner, null, () => 'now', save);
    attempt.change(edit, 2);
    await attempt.flush();
    expect(attempt.status()).toBe('failed');
    attempt.retry();
    await attempt.flush();
    expect(save.mock.calls[0]).toEqual(save.mock.calls[1]);
    expect(attempt.status()).toBe('queued');
    for (const status of [400, 401, 403, 404, 409, 422]) expect(canQueue(new HttpErrorResponse({ status }))).toBe(false);
    for (const status of [0, 503]) expect(canQueue(new HttpErrorResponse({ status }))).toBe(true);
  });

  it('does not forward old answers following a stale reset', async () => {
    const save = vi.fn(async () => 'saved' as const).mockRejectedValueOnce(new HttpErrorResponse({ status: 409 }));
    const attempt = new LessonAttempt(owner, null, () => 'now', save);
    attempt.change({ ...edit, resetTrainer: true }, 0);
    attempt.change(edit, 0);
    await attempt.flush();
    expect(attempt.status()).toBe('conflict');
    await attempt.flush();
    expect(save).toHaveBeenCalledTimes(1);
  });

  it('drains elapsed time once and ignores hidden and idle intervals', () => {
    const clock = new LessonActivity();
    clock.interact(100);
    expect(clock.take(1600)).toBe(1);
    clock.pause(2100);
    expect(clock.take(10000)).toBe(1);
    clock.interact(11000);
    expect(clock.take(600000)).toBe(300);
    expect(clock.take(700000)).toBe(0);
  });
});
