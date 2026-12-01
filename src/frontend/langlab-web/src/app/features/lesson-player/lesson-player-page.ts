import { DOCUMENT } from '@angular/common';
import { Component, computed, DestroyRef, effect, inject, resource, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom, map } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { ProgressApiService } from '../../core/progress/progress-api.service';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { SpeechService } from '../../core/speech/speech.service';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import { LessonLexemeItemDto } from '../../core/vocabulary/vocabulary.models';
import {
  LessonProgressChangeEvent,
  LessonReader,
  parseHandbookJson,
  UiBadge,
  UiCard,
  UiLessonHandbook,
  UiLink,
  UiStateBox,
} from '../../shared/ui';
import { CatalogApiService } from '../catalog/catalog-api.service';

const PROGRESS_DEBOUNCE_MS = 350;
const ACTIVE_TICK_MS = 5000;
const FLUSH_THRESHOLD_SEC = 30;
const IDLE_TIMEOUT_MS = 5 * 60 * 1000;

@Component({
  selector: 'll-lesson-player-page',
  imports: [LessonReader, RouterLink, TranslatePipe, UiBadge, UiCard, UiLessonHandbook, UiLink, UiStateBox],
  templateUrl: './lesson-player-page.html',
})
export class LessonPlayerPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(CatalogApiService);
  private readonly progressApi = inject(ProgressApiService);
  private readonly progressStore = inject(StudentProgressStore);
  private readonly sessionStore = inject(SessionStore);
  private readonly vocabApi = inject(VocabularyApiService);
  protected readonly speech = inject(SpeechService);
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);

  private saveTimer: ReturnType<typeof setTimeout> | null = null;
  private activityTimer: ReturnType<typeof setInterval> | null = null;
  private lastInteractionAt = Date.now();
  private bufferedActiveSec = 0;
  private activeLessonIdForTracking = '';

  protected readonly lessonId = toSignal(
    this.route.paramMap.pipe(map((params) => params.get('id') ?? '')),
    { initialValue: this.route.snapshot.paramMap.get('id') ?? '' },
  );

  protected readonly lessonResource = resource({
    params: () => this.lessonId(),
    loader: ({ params }) => firstValueFrom(this.api.getLesson(params)),
  });

  protected readonly vocabRefreshTick = signal(0);
  protected readonly lessonVocabResource = resource({
    params: () => ({ id: this.lessonId(), tick: this.vocabRefreshTick() }),
    loader: ({ params }) =>
      params.id ? firstValueFrom(this.vocabApi.getLessonVocabulary(params.id)) : Promise.resolve([]),
  });

  protected readonly lessonLexemes = computed<readonly LessonLexemeItemDto[]>(
    () => this.lessonVocabResource.value() ?? [],
  );
  protected readonly savingLexemeId = signal<string | null>(null);

  protected readonly lesson = computed(() => this.lessonResource.value() ?? null);
  protected readonly handbook = computed(() => parseHandbookJson(this.lesson()?.contentJson));
  protected readonly savingProgress = signal(false);
  protected readonly localCompletedIds = signal<ReadonlySet<string>>(new Set());

  protected readonly completedLessonIds = computed(() => {
    const serverIds = this.lesson()?.completedLessonIds ?? [];
    const merged = new Set<string>(serverIds);
    for (const id of this.localCompletedIds()) {
      merged.add(id);
    }
    return merged;
  });

  protected readonly totalSyllabusLessons = computed(() =>
    (this.lesson()?.syllabus ?? []).reduce((sum, m) => sum + m.lessons.length, 0),
  );

  protected readonly courseProgressPercent = computed(() => {
    const total = this.totalSyllabusLessons();
    if (total === 0) return 0;
    return Math.min(100, Math.round((this.completedLessonIds().size / total) * 100));
  });

  constructor() {
    effect(() => {
      const nextLessonId = this.lessonId();
      if (this.activeLessonIdForTracking && this.activeLessonIdForTracking !== nextLessonId) {
        this.flushActiveDuration(this.activeLessonIdForTracking);
      }
      this.activeLessonIdForTracking = nextLessonId;
      this.lastInteractionAt = Date.now();
    });

    const onUserActivity = () => {
      this.lastInteractionAt = Date.now();
    };

    const onVisibilityChange = () => {
      if (this.document.visibilityState === 'hidden') {
        this.flushActiveDuration(this.activeLessonIdForTracking);
      } else {
        this.lastInteractionAt = Date.now();
      }
    };

    const win = this.document.defaultView;
    win?.addEventListener('pointerdown', onUserActivity, { passive: true });
    win?.addEventListener('keydown', onUserActivity, { passive: true });
    win?.addEventListener('scroll', onUserActivity, { passive: true });
    this.document.addEventListener('visibilitychange', onVisibilityChange);

    this.activityTimer = setInterval(() => {
      if (
        this.document.visibilityState === 'visible' &&
        Date.now() - this.lastInteractionAt < IDLE_TIMEOUT_MS &&
        this.activeLessonIdForTracking
      ) {
        this.bufferedActiveSec += Math.round(ACTIVE_TICK_MS / 1000);
        if (this.bufferedActiveSec >= FLUSH_THRESHOLD_SEC) {
          this.flushActiveDuration(this.activeLessonIdForTracking);
        }
      }
    }, ACTIVE_TICK_MS);

    this.destroyRef.onDestroy(() => {
      if (this.saveTimer !== null) {
        clearTimeout(this.saveTimer);
      }
      if (this.activityTimer !== null) {
        clearInterval(this.activityTimer);
      }
      win?.removeEventListener('pointerdown', onUserActivity);
      win?.removeEventListener('keydown', onUserActivity);
      win?.removeEventListener('scroll', onUserActivity);
      this.document.removeEventListener('visibilitychange', onVisibilityChange);
      this.flushActiveDuration(this.activeLessonIdForTracking);
    });
  }

  protected isLessonCompleted(id: string): boolean {
    return this.completedLessonIds().has(id);
  }

  protected speakLexeme(text: string): void {
    void this.speech.speak(text, 'es-ES');
  }

  protected async saveLexemeToDictionary(lex: LessonLexemeItemDto): Promise<void> {
    if (lex.savedUserWordId || this.savingLexemeId()) return;
    this.savingLexemeId.set(lex.lexemeId);
    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          lexemeId: lex.lexemeId,
          example: lex.contextExample,
          sourceType: 'Lesson',
          sourceId: this.lessonId(),
        }),
      );
      this.vocabRefreshTick.update((t) => t + 1);
    } finally {
      this.savingLexemeId.set(null);
    }
  }

  protected onProgressChange(event: LessonProgressChangeEvent): void {
    const currentLessonId = this.lessonId();
    if (!currentLessonId) return;

    this.lastInteractionAt = Date.now();

    if (event.isCompleted) {
      this.localCompletedIds.update((set) => new Set([...set, currentLessonId]));
    }

    if (this.saveTimer !== null) {
      clearTimeout(this.saveTimer);
      this.saveTimer = null;
    }

    const persist = () => {
      this.savingProgress.set(true);
      void firstValueFrom(
        this.api.saveLessonProgress(currentLessonId, {
          progressPercent: event.progressPercent,
          isCompleted: event.isCompleted,
          stateJson: event.stateJson,
        }),
      )
        .then(() => {
          if (event.isCompleted) {
            void this.progressStore.loadRewards(this.sessionStore.user()?.activeTargetLanguage);
          }
        })
        .catch(() => {
          // Keep local interactive state usable even on transient network hiccups
        })
        .finally(() => {
          this.savingProgress.set(false);
        });
    };

    if (event.isCompleted) {
      persist();
    } else {
      this.saveTimer = setTimeout(persist, PROGRESS_DEBOUNCE_MS);
    }
  }

  private flushActiveDuration(lessonId: string): void {
    const seconds = this.bufferedActiveSec;
    if (!lessonId || seconds <= 0) {
      return;
    }

    this.bufferedActiveSec = 0;
    const eventId = `pos-${lessonId}-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;

    void firstValueFrom(
      this.progressApi.recordLessonPosition(lessonId, {
        activeDurationSec: seconds,
        eventId,
      }),
    )
      .then((res) => {
        if (res.dailyGoalBonusXp > 0) {
          void this.progressStore.loadRewards(this.sessionStore.user()?.activeTargetLanguage);
        }
      })
      .catch(() => {
        // Non-blocking background heartbeat
      });
  }
}
