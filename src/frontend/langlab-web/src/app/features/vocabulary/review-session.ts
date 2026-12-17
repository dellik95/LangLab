import { signal } from '@angular/core';
import { newActionId } from '../../core/api/action-id';
import type { CompleteSrsSessionResponse, DueReviewCardDto, SrsRatingValue } from '../../core/vocabulary/vocabulary.models';

const MIN_SESSION_SECONDS = 15;
const MILLISECONDS_PER_SECOND = 1000;

interface Rating {
  cardId: string;
  version?: number;
  rating: SrsRatingValue;
  requestId: string;
  last: boolean;
}
interface Completion { key: string; seconds: number; count: number }
interface Pending {
  key: string;
  started: number;
  count: number;
  rating?: Rating;
  completion?: Completion;
}

// Store only the outstanding command, never vocabulary text or a copy of the queue.
export class ReviewSession {
  readonly busy = signal(false);
  readonly done = signal<CompleteSrsSessionResponse | null>(null);
  readonly pending = signal<Pending>({ key: newActionId(), started: Date.now(), count: 0 });

  constructor(private readonly storageKey: string | null) {
    if (!storageKey) return;
    try {
      const raw = sessionStorage.getItem(storageKey);
      if (!raw) return;
      const saved = JSON.parse(raw) as Pending;
      if (typeof saved?.key === 'string' && Number.isSafeInteger(saved.count) && Number.isFinite(saved.started) &&
          (saved.rating?.requestId || saved.completion?.key === saved.key)) this.pending.set(saved);
    } catch { /* Unavailable browser storage. In-memory retries remain idempotent. */ }
  }

  private commit(pending: Pending) {
    this.pending.set(pending);
    if (!this.storageKey) return;
    try {
      if (pending.rating || pending.completion) sessionStorage.setItem(this.storageKey, JSON.stringify(pending));
      else sessionStorage.removeItem(this.storageKey);
    } catch { /* Keep the same in-memory operation. */ }
  }

  begin(card: Pick<DueReviewCardDto, 'userWordId' | 'version'>, rating: SrsRatingValue, last: boolean) {
    const current = this.pending();
    if (current.rating) return current.rating;
    const command = { cardId: card.userWordId, version: card.version, requestId: newActionId(), rating, last };
    this.commit({ ...current, rating: command });
    return command;
  }

  rated() {
    const current = this.pending();
    const count = current.count + 1;
    const seconds = Math.max(MIN_SESSION_SECONDS, Math.round((Date.now() - current.started) / MILLISECONDS_PER_SECOND));
    this.commit({ ...current, count, rating: undefined,
      completion: current.rating?.last ? { key: current.key, count, seconds } : undefined });
  }

  completed(summary: CompleteSrsSessionResponse) {
    this.commit({ ...this.pending(), completion: undefined });
    this.done.set(summary);
  }

  restart() {
    this.done.set(null);
    this.commit({ key: newActionId(), started: Date.now(), count: 0 });
  }
}
