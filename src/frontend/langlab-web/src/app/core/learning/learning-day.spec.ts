import { TestBed } from '@angular/core/testing';
import { learningDay } from './learning-day';

it('advances the learning date at the UTC day boundary without navigation', () => {
  vi.useFakeTimers();
  try {
    vi.setSystemTime(new Date('2026-12-31T23:59:59.999Z'));
    const day = TestBed.runInInjectionContext(() => learningDay());
    expect(day()).toBe('2026-12-31');
    vi.advanceTimersByTime(1);
    expect(day()).toBe('2027-01-01');
  } finally {
    TestBed.resetTestingModule();
    vi.useRealTimers();
  }
});
