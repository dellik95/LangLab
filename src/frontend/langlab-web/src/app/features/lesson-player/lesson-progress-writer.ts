import { effect, inject, Service, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { newActionId } from '../../core/api/action-id';
import { ApiErrorKind, normalizeHttpError } from '../../core/api/api-error.model';
import { PublishedLessonsApiService } from '../../core/content/published-lessons-api.service';
import type { LessonProgressDto } from '../../core/content/course.models';
import { INITIAL_TRAINER_GENERATION } from '../../core/offline/offline.models';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { ProgressApiService } from '../../core/progress/progress-api.service';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import type { LessonProgressChangeEvent } from '../../shared/ui/lesson-handbook/handbook.models';

const PROGRESS_DEBOUNCE_MS = 350;
export type SaveStatus = 'idle' | 'pending' | 'saved' | 'queued' | 'failed' | 'conflict';
export interface LessonOwner {
  readonly userId: string;
  readonly lessonId: string;
  readonly session: number;
  readonly lessonVersion?: number;
}
interface Snapshot extends LessonProgressChangeEvent {
  readonly positionOnly: boolean;
  readonly eventId: string;
  readonly expectedGeneration: string;
  readonly occurredAtUtc: string;
  readonly activeDurationSec: number;
}

export function canQueue(error: unknown): boolean {
  const { kind, status } = normalizeHttpError(error);
  return kind === ApiErrorKind.Network || status === 408 || status === 429 || status >= 500;
}

// A channel owns one lesson and login. Its writes outlive the route component.
export class LessonAttempt {
  readonly status = signal<SaveStatus>('idle');
  private timer?: ReturnType<typeof setTimeout>;
  private draft?: Snapshot;
  private readonly queue: Snapshot[] = [];
  private running?: Promise<void>;
  private generation: string;
  private latest: LessonProgressChangeEvent;

  constructor(
    readonly owner: LessonOwner,
    progress: LessonProgressDto | null,
    private readonly timestamp: () => string,
    private readonly save: (snapshot: Snapshot) => Promise<'saved' | 'queued'>,
    private readonly online: () => boolean = () => true,
  ) {
    this.generation = progress?.trainerGeneration ?? INITIAL_TRAINER_GENERATION;
    this.latest = {
      progressPercent: progress?.progressPercent ?? 0, isCompleted: progress?.isCompleted ?? false,
      stateJson: progress?.stateJson ?? '{}', lastSectionId: progress?.lastSectionId,
    };
  }

  change(event: LessonProgressChangeEvent, seconds: number, positionOnly = false): void {
    if (this.status() === 'conflict') return;
    this.latest = { ...event, resetTrainer: false };
    const snapshot: Snapshot = {
      ...event, positionOnly, eventId: newActionId(), occurredAtUtc: this.timestamp(),
      expectedGeneration: this.generation, activeDurationSec: seconds + (this.draft?.activeDurationSec ?? 0),
    };
    this.draft = snapshot;
    if (event.resetTrainer) this.generation = snapshot.eventId;
    if (this.status() !== 'failed') this.status.set('pending');
    clearTimeout(this.timer);
    if (event.resetTrainer || event.isCompleted || event.lastSectionId === 'handbook-games') {
      void this.flush();
    } else {
      this.timer = setTimeout(() => void this.flush(), PROGRESS_DEBOUNCE_MS);
    }
  }

  leave(seconds: number, anchor: string | null): void {
    if (seconds || (anchor && anchor !== this.latest.lastSectionId)) {
      const positionOnly = !this.draft && !this.queue.length && this.status() !== 'queued' && this.online();
      this.change({ ...this.latest, lastSectionId: anchor ?? this.latest.lastSectionId }, seconds, positionOnly);
    }
    void this.flush();
  }

  retry(): void {
    if (this.status() !== 'failed') return;
    this.status.set('pending');
    void this.flush();
  }

  flush(): Promise<void> {
    clearTimeout(this.timer);
    if (this.draft) {
      this.queue.push(this.draft);
      this.draft = undefined;
    }
    if (this.running) return this.running;
    if (!this.queue.length || this.status() === 'failed') return Promise.resolve();
    return this.running = this.drain().finally(() => {
      this.running = undefined;
      if (this.queue.length && this.status() === 'pending') void this.flush();
    });
  }

  restore(progress: LessonProgressDto | null): LessonProgressDto | null {
    if (!this.queue.length && this.status() !== 'queued') return progress;
    return {
      lessonId: this.owner.lessonId, updatedAtUtc: this.queue.at(-1)?.occurredAtUtc ?? progress?.updatedAtUtc ?? '',
      completedAtUtc: progress?.completedAtUtc ?? null, ...this.latest, trainerGeneration: this.generation,
    };
  }

  private async drain(): Promise<void> {
    while (this.queue.length) {
      try {
        const outcome = await this.save(this.queue[0]);
        this.queue.shift();
        if (!this.draft && !this.queue.length) this.status.set(outcome);
      } catch (error) {
        if (normalizeHttpError(error).kind === ApiErrorKind.Conflict) {
          this.queue.length = 0;
          this.draft = undefined;
          this.status.set('conflict');
        } else {
          this.status.set('failed');
        }
        return;
      }
    }
  }
}

@Service()
export class LessonProgressWriter {
  private readonly session = inject(SessionStore);
  private readonly api = inject(PublishedLessonsApiService);
  private readonly offline = inject(OfflineStorageService);
  private readonly rewards = inject(StudentProgressStore);
  private readonly positions = inject(ProgressApiService);
  private readonly attempts = new Map<string, LessonAttempt>();
  private lastTime = 0;

  constructor() {
    effect(() => {
      const session = this.session.sessionGeneration();
      for (const [id, attempt] of this.attempts) {
        if (attempt.owner.session !== session) this.attempts.delete(id);
      }
    });
  }

  async settle(owner: LessonOwner): Promise<void> {
    const attempt = this.attempts.get(owner.lessonId);
    if (attempt && this.current(attempt.owner)) await attempt.flush();
  }

  open(owner: LessonOwner, progress: LessonProgressDto | null, queued = false): LessonAttempt {
    const previous = this.attempts.get(owner.lessonId);
    if (previous && previous.owner.lessonVersion === owner.lessonVersion && this.current(previous.owner) && previous.status() === 'failed') return previous;
    const timestamp = () => {
      this.lastTime = Math.max(Date.now(), this.lastTime + 1);
      return new Date(this.lastTime).toISOString();
    };
    for (const [id, channel] of this.attempts) {
      if (['saved', 'idle', 'queued', 'conflict'].includes(channel.status())) this.attempts.delete(id);
    }
    const attempt = new LessonAttempt(owner, progress, timestamp, payload => this.persist(owner, payload),
      () => this.offline.isOnline() && !this.session.isOfflineSession());
    if (queued) attempt.status.set('queued');
    this.attempts.set(owner.lessonId, attempt);
    return attempt;
  }

  private current(owner: LessonOwner): boolean {
    return owner.userId === this.session.user()?.id && owner.session === this.session.sessionGeneration();
  }

  private async persist(owner: LessonOwner, snapshot: Snapshot): Promise<'saved' | 'queued'> {
    if (!this.current(owner)) throw new Error('Session changed');
    const { positionOnly, ...change } = snapshot;
    const payload = { ...change, expectedLessonVersion: owner.lessonVersion };
    // A heartbeat must never overwrite answers submitted by another tab.
    if (positionOnly) {
      const { eventId, activeDurationSec, lastSectionId, occurredAtUtc, expectedGeneration } = payload;
      const result = await firstValueFrom(this.positions.recordLessonPosition(owner.lessonId, {
        eventId, activeDurationSec, lastSectionId, occurredAtUtc, expectedGeneration, expectedLessonVersion: owner.lessonVersion,
      }));
      if (result.dailyGoalBonusXp > 0 && this.current(owner)) void this.rewards.loadRewards(this.session.user()?.activeTargetLanguage);
      return 'saved';
    }
    const queue = async () => {
      if (!this.current(owner) || !this.session.hasOfflineAccess()) throw new Error('Offline save unavailable');
      await this.offline.saveLocalLessonProgress(owner.userId, owner.lessonId, payload);
      return 'queued' as const;
    };
    if (!this.offline.isOnline() || this.session.isOfflineSession()) return queue();
    if (this.session.hasOfflineAccess() && this.offline.pendingSyncCount() &&
        (await this.offline.listPendingActions(owner.userId)).some(item => item.lessonId === owner.lessonId)) return queue();
    if (!this.current(owner)) throw new Error('Session changed');
    try {
      await firstValueFrom(this.api.saveLessonProgress(owner.lessonId, payload));
    } catch (error) {
      if (!canQueue(error)) throw error;
      return queue();
    }
    if (payload.isCompleted && this.current(owner)) void this.rewards.loadRewards(this.session.user()?.activeTargetLanguage);
    return 'saved';
  }
}
