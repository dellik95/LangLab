import { DestroyRef, inject, signal } from '@angular/core';
import { DOCUMENT } from '@angular/common';

const dayKey = (date: Date) => date.toISOString().slice(0, 10);

// Challenges and leaderboard periods use the server's UTC calendar.
export function learningDay() {
  const document = inject(DOCUMENT);
  const day = signal(dayKey(new Date()));
  let timer: ReturnType<typeof setTimeout>;
  const schedule = () => {
    clearTimeout(timer);
    const now = new Date();
    day.set(dayKey(now));
    const tomorrow = Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate() + 1);
    timer = setTimeout(schedule, tomorrow - now.getTime());
  };
  schedule();
  document.addEventListener('visibilitychange', schedule);
  inject(DestroyRef).onDestroy(() => {
    clearTimeout(timer);
    document.removeEventListener('visibilitychange', schedule);
  });
  return day.asReadonly();
}
