import { PublishedLessonsApiService } from '../../core/content/published-lessons-api.service';
import { LessonReportsApiService } from '../../core/content/lesson-reports-api.service';
import { DOCUMENT } from '@angular/common';
import { Component, computed, DestroyRef, effect, inject, resource, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom, map } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { INITIAL_TRAINER_GENERATION, OfflineStorageService } from '../../core/offline/offline-storage.service';
import { newActionId } from '../../core/api/action-id';
import { normalizeHttpError } from '../../core/api/api-error.model';
import { HttpStatus } from '../../core/constants/app.constants';
import { ProgressApiService } from '../../core/progress/progress-api.service';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import { LessonLexemeItemDto } from '../../core/vocabulary/vocabulary.models';
import {
  handbookFlashcards,
  LessonProgressChangeEvent,
  LessonProgressState,
  parseHandbookJson,
  parseProgressState,
} from '../../shared/ui/lesson-handbook/handbook.models';
import { LessonReader } from '../../shared/ui/lesson-reader/lesson-reader';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiLink,
  UiSelect,
  UiSelectOption,
  UiStateBox,
  UiTextarea,
} from '../../shared/ui';
import { UiInteractiveText } from '../../shared/ui/word-popover/ui-interactive-text';
import { UiLessonHandbook } from '../../shared/ui/lesson-handbook/ui-lesson-handbook';
import { UiSpeakButton } from '../../shared/ui/speak-button/ui-speak-button';

const PROGRESS_DEBOUNCE_MS = 350;
const ACTIVE_TICK_MS = 5000;
const FLUSH_THRESHOLD_SEC = 30;
const IDLE_TIMEOUT_MS = 5 * 60 * 1000;

@Component({
  selector: 'll-lesson-player-page',
  imports: [
    LessonReader,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiInteractiveText,
    UiLessonHandbook,
    UiLink,
    UiSelect,
    UiSpeakButton,
    UiStateBox,
    UiTextarea,
  ],
  templateUrl: './lesson-player-page.html',
})
export class LessonPlayerPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(PublishedLessonsApiService);
  private readonly progressApi = inject(ProgressApiService);
  private readonly progressStore = inject(StudentProgressStore);
  private readonly sessionStore = inject(SessionStore);
  protected readonly offlineStorage = inject(OfflineStorageService);
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly lessonReportsApi = inject(LessonReportsApiService);
  private readonly i18n = inject(I18nStore);
  private readonly document = inject(DOCUMENT);

  protected readonly showIssueForm = signal(false);
  protected readonly issueCategory = signal('Typo');
  protected readonly issueDescription = signal('');
  protected readonly submittingIssue = signal(false);
  protected readonly issueSubmittedNotice = signal<string | null>(null);
  protected readonly issueCategoryOptions = computed<readonly UiSelectOption[]>(() =>
    [
          { value: 'Typo', label: this.i18n.translate('controls.typo') },
          { value: 'Translation', label: this.i18n.translate('controls.translation') },
          { value: 'Audio', label: this.i18n.translate('controls.audio') },
          { value: 'Exercise', label: this.i18n.translate('controls.exercise') },
        ],
  );

  protected async submitLessonIssue(): Promise<void> {
    const id = this.lessonId();
    const desc = this.issueDescription().trim();
    if (!id || desc.length < 5 || this.submittingIssue()) return;
    this.submittingIssue.set(true);
    this.issueSubmittedNotice.set(null);
    try {
      await firstValueFrom(this.lessonReportsApi.reportStudentLessonIssue(id, this.issueCategory(), desc));
      this.issueDescription.set('');
      this.showIssueForm.set(false);
      this.issueSubmittedNotice.set(
        this.i18n.translate('notices.reported'),
      );
    } finally {
      this.submittingIssue.set(false);
    }
  }
  private readonly destroyRef = inject(DestroyRef);

  private progressSave: Promise<void> = Promise.resolve();
  private readonly generations = new Map<string, string>();
  private lastProgressTime = 0;
  private saveTimer: ReturnType<typeof setTimeout> | null = null;
  private positionSyncTimer: ReturnType<typeof setTimeout> | null = null;
  private activityTimer: ReturnType<typeof setInterval> | null = null;
  private sectionObserver: IntersectionObserver | null = null;
  private resumeTimer: ReturnType<typeof setTimeout> | null = null;
  private lastInteractionAt = Date.now();
  private bufferedActiveSec = 0;
  private activeLessonIdForTracking = '';
  private lastTrackedSectionId: string | null = null;
  private lastSentSectionId: string | null = null;
  private lastResumedLessonId = '';
  private suppressObserverUntil = 0;
  private userHasScrolled = false;

  protected readonly lessonId = toSignal(
    this.route.paramMap.pipe(map((params) => params.get('id') ?? '')),
    { initialValue: this.route.snapshot.paramMap.get('id') ?? '' },
  );

  private readonly routeFragment = toSignal(this.route.fragment, {
    initialValue: this.route.snapshot.fragment,
  });

  protected readonly resumedFromAnchor = signal<string | null>(null);
  protected readonly loadedFromOfflineCache = signal(false);

  protected readonly lessonResource = resource({
    params: () => ({ id: this.lessonId(), locale: this.i18n.locale(), isOnline: this.offlineStorage.isOnline() }),
    loader: async ({ params }) => {
      // Fetch the handbook in parallel with the lesson. The deferred view owns retry and error UI.
      void import('../../shared/ui/lesson-handbook/ui-lesson-handbook').catch(() => undefined);
      const loadOffline = async () => {
        const userId = this.sessionStore.user()?.id;
        if (!userId || !this.sessionStore.hasOfflineAccess()) return null;
        const cached = await this.offlineStorage.findLessonAsPublishedDto(userId, params.id);
        if (cached) {
          this.loadedFromOfflineCache.set(true);
        }
        return cached;
      };

      if (!params.isOnline) {
        const cached = await loadOffline();
        if (cached) return cached;
      }

      try {
        const live = await firstValueFrom(this.api.getLesson(params.id));
        this.loadedFromOfflineCache.set(false);
        return live;
      } catch (err) {
        const cached = await loadOffline();
        if (cached) return cached;
        throw err;
      }
    },
  });

  protected readonly vocabRefreshTick = signal(0);
  protected readonly lessonVocabResource = resource({
    params: () => ({
      id: this.lessonId(),
      tick: this.vocabRefreshTick(),
      isOnline: this.offlineStorage.isOnline(),
    }),
    loader: async ({ params }) => {
      if (!params.id || !params.isOnline) return [];
      try {
        return await firstValueFrom(this.vocabApi.getLessonVocabulary(params.id));
      } catch {
        return [];
      }
    },
  });

  protected readonly lessonLexemes = computed<readonly LessonLexemeItemDto[]>(
    () => this.lessonVocabResource.value() ?? [],
  );
  protected readonly savingLexemeId = signal<string | null>(null);

  protected readonly lesson = computed(() => this.lessonResource.value() ?? null);
  protected readonly handbook = computed(() => parseHandbookJson(this.lesson()?.contentJson, this.i18n.locale()));
  protected readonly savingProgress = signal(false);
  private readonly completionOverrides = signal<ReadonlyMap<string, boolean>>(new Map());

  // Live lesson progress state synced immediately with UiLessonHandbook for the right outline menu
  private readonly livePercentOverride = signal<{ lessonId: string; percent: number } | null>(null);
  private readonly liveStateOverride = signal<{ lessonId: string; state: LessonProgressState } | null>(null);
  protected readonly activeOutlineId = signal<string | null>(null);
  protected readonly mobileOutlineOpen = signal(false);

  protected readonly liveLessonPercent = computed(() => {
    const currentId = this.lessonId();
    const override = this.livePercentOverride();
    if (override && override.lessonId === currentId) {
      return override.percent;
    }
    const progress = this.lesson()?.progress;
    if (progress?.isCompleted) return 100;
    return progress?.progressPercent ?? 0;
  });

  protected readonly liveLessonState = computed<LessonProgressState>(() => {
    const currentId = this.lessonId();
    const override = this.liveStateOverride();
    if (override && override.lessonId === currentId) {
      return override.state;
    }
    return parseProgressState(this.lesson()?.progress?.stateJson);
  });

  protected readonly completedSectionIds = computed(
    () => new Set(this.liveLessonState().completedSections),
  );

  protected readonly flashcards = computed(() => {
    const hb = this.handbook();
    return hb ? handbookFlashcards(hb) : [];
  });

  protected readonly flashcardsCompleted = computed(() => {
    const cards = this.flashcards();
    const studied = new Set(this.liveLessonState().studiedWords);
    return cards.length > 0 && cards.every((card) => studied.has(card.target));
  });

  protected readonly handbookHasGames = computed(() => this.flashcards().length > 0);

  protected readonly handbookHasPractice = computed(() => {
    const p = this.handbook()?.practice;
    return Boolean(p && (p.words.length > 0 || p.gaps.length > 0 || p.translations.length > 0));
  });

  protected readonly handbookQuizAnsweredCount = computed(() => {
    const answers = this.liveLessonState().quizAnswers;
    return Object.keys(answers).length;
  });

  protected readonly completedLessonIds = computed(() => {
    const serverIds = this.lesson()?.completedLessonIds ?? [];
    const merged = new Set<string>(serverIds);
    for (const [id, completed] of this.completionOverrides()) {
      if (completed) merged.add(id);
      else merged.delete(id);
    }
    return merged;
  });

  protected readonly totalSyllabusLessons = computed(() =>
    (this.lesson()?.syllabus ?? []).reduce((sum, m) => sum + m.lessons.length, 0),
  );

  constructor() {
    effect(() => {
      const nextLessonId = this.lessonId();
      if (this.activeLessonIdForTracking && this.activeLessonIdForTracking !== nextLessonId) {
        this.flushActiveDuration(this.activeLessonIdForTracking);
      }
      this.activeLessonIdForTracking = nextLessonId;
      this.lastTrackedSectionId = null;
      this.lastSentSectionId = null;
      this.userHasScrolled = false;
      this.resumedFromAnchor.set(null);
      this.lastInteractionAt = Date.now();
    });

    // Auto-resume started lessons to the last visited / first incomplete section once rendered
    effect(() => {
      const currentLesson = this.lesson();
      const hb = this.handbook();
      const fragment = this.routeFragment();
      if (!currentLesson || currentLesson.id !== this.lessonId()) {
        return;
      }

      this.scheduleSectionObserver(currentLesson.id);

      if (this.lastResumedLessonId === currentLesson.id) {
        return;
      }
      this.lastResumedLessonId = currentLesson.id;

      const targetAnchor = this.resolveResumeAnchor(currentLesson, hb, fragment);
      if (targetAnchor) {
        this.scheduleResumeScroll(targetAnchor, !fragment);
      }
    });

    const onUserActivity = () => {
      this.lastInteractionAt = Date.now();
    };

    const onUserScroll = () => {
      this.lastInteractionAt = Date.now();
      if (Date.now() >= this.suppressObserverUntil) {
        this.userHasScrolled = true;
      }
    };

    const onVisibilityChange = () => {
      if (this.document.visibilityState === 'hidden') {
        this.flushActiveDuration(this.activeLessonIdForTracking);
      } else {
        this.lastInteractionAt = Date.now();
      }
    };

    const win = this.document.defaultView;
    const scrollContainer = this.document.getElementById('main-content');
    win?.addEventListener('pointerdown', onUserActivity, { passive: true });
    win?.addEventListener('keydown', onUserActivity, { passive: true });
    win?.addEventListener('scroll', onUserScroll, { passive: true });
    scrollContainer?.addEventListener('scroll', onUserScroll, { passive: true });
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
      this.isDestroyed = true;
      if (this.saveTimer !== null) {
        clearTimeout(this.saveTimer);
      }
      if (this.positionSyncTimer !== null) {
        clearTimeout(this.positionSyncTimer);
      }
      if (this.resumeTimer !== null) {
        clearTimeout(this.resumeTimer);
      }
      if (this.sectionObserverTimer !== null) {
        clearTimeout(this.sectionObserverTimer);
      }
      if (this.activityTimer !== null) {
        clearInterval(this.activityTimer);
      }
      this.sectionObserver?.disconnect();
      win?.removeEventListener('pointerdown', onUserActivity);
      win?.removeEventListener('keydown', onUserActivity);
      win?.removeEventListener('scroll', onUserScroll);
      scrollContainer?.removeEventListener('scroll', onUserScroll);
      this.document.removeEventListener('visibilitychange', onVisibilityChange);
      this.flushActiveDuration(this.activeLessonIdForTracking);
    });
  }

  protected isLessonCompleted(id: string): boolean {
    return this.completedLessonIds().has(id);
  }

  protected scrollToAnchor(elementId: string): void {
    const wasMobileOpen = this.mobileOutlineOpen();
    this.suppressObserverUntil = Date.now() + 900;
    this.activeOutlineId.set(elementId);
    this.mobileOutlineOpen.set(false);
    this.recordCurrentAnchor(elementId);
    this.schedulePositionSync();

    const doScroll = () => {
      const el = this.document.getElementById(elementId);
      el?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    };

    if (wasMobileOpen) {
      setTimeout(doScroll, 40);
    } else {
      doScroll();
    }
  }

  protected scrollToTop(): void {
    this.resumedFromAnchor.set(null);
    this.suppressObserverUntil = Date.now() + 700;
    const main = this.document.getElementById('main-content');
    if (main && main.scrollHeight > main.clientHeight) {
      main.scrollTo({ top: 0, behavior: 'smooth' });
    } else {
      this.document.defaultView?.scrollTo({ top: 0, behavior: 'smooth' });
    }
  }

  protected dismissResumedBanner(): void {
    this.resumedFromAnchor.set(null);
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
    const parsedState = parseProgressState(event.stateJson);
    const sectionAnchor = event.lastSectionId ?? parsedState.lastAnchorId ?? this.lastTrackedSectionId;
    if (sectionAnchor) {
      this.activeOutlineId.set(sectionAnchor);
      this.recordCurrentAnchor(sectionAnchor);
    }

    this.livePercentOverride.set({
      lessonId: currentLessonId,
      percent: event.isCompleted ? 100 : event.progressPercent,
    });
    this.liveStateOverride.set({
      lessonId: currentLessonId,
      state: parsedState,
    });

    if (event.isCompleted || event.resetTrainer) {
      this.completionOverrides.update(values => new Map(values).set(currentLessonId, event.isCompleted));
    }

    if (this.saveTimer !== null) {
      clearTimeout(this.saveTimer);
      this.saveTimer = null;
    }

    const userId = this.sessionStore.user()?.id;
    const generationKey = `${userId}:${currentLessonId}`;
    const initialGeneration = this.lesson()?.progress?.trainerGeneration ?? INITIAL_TRAINER_GENERATION;
    const persist = async () => {
      if (userId !== this.sessionStore.user()?.id) return;
      const eventId = newActionId();
      this.lastProgressTime = Math.max(Date.now(), this.lastProgressTime + 1);
      const offline = !this.offlineStorage.isOnline() || this.sessionStore.isOfflineSession();
      const payload = {
        eventId,
        expectedGeneration: this.generations.get(generationKey) ?? initialGeneration,
        occurredAtUtc: new Date(this.lastProgressTime).toISOString(),
        activeDurationSec: offline ? this.bufferedActiveSec : 0,
        progressPercent: event.progressPercent,
        isCompleted: event.isCompleted,
        stateJson: event.stateJson,
        resetTrainer: event.resetTrainer,
        lastSectionId: sectionAnchor ?? null,
      };
      const persistOffline = async () => {
        if (!userId || !this.sessionStore.hasOfflineAccess()) return;
        try {
          await this.offlineStorage.saveLocalLessonProgress(userId, currentLessonId, payload);
        } catch {
          // The shell reports failed storage. Keep the buffered duration and generation for retry.
          return;
        }
        this.bufferedActiveSec = Math.max(0, this.bufferedActiveSec - payload.activeDurationSec);
        if (event.resetTrainer) this.generations.set(generationKey, eventId);
      };

      this.savingProgress.set(true);
      try {
        if (offline) {
          await persistOffline();
          return;
        }

        try {
          const saved = await firstValueFrom(this.api.saveLessonProgress(currentLessonId, payload));
          if (saved.trainerGeneration) this.generations.set(generationKey, saved.trainerGeneration);
        } catch (error) {
          const { status } = normalizeHttpError(error);
          if (status === HttpStatus.Conflict) {
            this.generations.delete(generationKey);
            if (currentLessonId === this.lessonId()) {
              this.livePercentOverride.set(null);
              this.liveStateOverride.set(null);
              this.completionOverrides.update(values => {
                const next = new Map(values);
                next.delete(currentLessonId);
                return next;
              });
              this.lessonResource.reload();
            }
            return;
          }
          await persistOffline();
          return;
        }
        if (sectionAnchor && currentLessonId === this.lessonId()) {
          this.lastSentSectionId = sectionAnchor;
        }
        if (event.isCompleted) {
          void this.progressStore.loadRewards(this.sessionStore.user()?.activeTargetLanguage);
        }
      } finally {
        this.savingProgress.set(false);
      }
    };

    const enqueue = () => {
      // A late save from the previous round must not overwrite the new attempt.
      this.progressSave = this.progressSave.then(persist, persist);
    };
    if (event.isCompleted || event.resetTrainer || event.lastSectionId === 'handbook-games') {
      enqueue();
    } else {
      this.saveTimer = setTimeout(enqueue, PROGRESS_DEBOUNCE_MS);
    }
  }

  private flushActiveDuration(lessonId: string): void {
    const seconds = this.bufferedActiveSec;
    const sectionId = this.lastTrackedSectionId;
    const sectionChanged = Boolean(sectionId && sectionId !== this.lastSentSectionId);
    if (!lessonId || (seconds <= 0 && !sectionChanged)) {
      return;
    }

    if (!this.offlineStorage.isOnline() || this.sessionStore.isOfflineSession()) {
      return;
    }

    this.bufferedActiveSec = 0;
    if (sectionId) {
      this.lastSentSectionId = sectionId;
    }
    const eventId = `pos-${lessonId}-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;

    void firstValueFrom(
      this.progressApi.recordLessonPosition(lessonId, {
        activeDurationSec: seconds,
        lastSectionId: sectionId,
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

  private recordCurrentAnchor(anchorId: string): void {
    const currentLessonId = this.lessonId();
    if (!currentLessonId || !anchorId) return;
    this.lastTrackedSectionId = anchorId;
    try {
      this.document.defaultView?.localStorage?.setItem(
        `langlab:lesson-pos:${currentLessonId}`,
        anchorId,
      );
    } catch {
      // Ignore storage quota or private-mode restrictions
    }
  }

  private readLocalAnchor(lessonId: string): string | null {
    try {
      const value = this.document.defaultView?.localStorage?.getItem(
        `langlab:lesson-pos:${lessonId}`,
      );
      return value && value.trim().length > 0 ? value.trim() : null;
    } catch {
      return null;
    }
  }

  private resolveResumeAnchor(
    lesson: { id: string; progress: { progressPercent: number; isCompleted: boolean; stateJson: string; lastSectionId?: string | null } | null },
    hb: ReturnType<typeof parseHandbookJson>,
    fragment: string | null,
  ): string | null {
    if (fragment && fragment.trim().length > 0) {
      return fragment.trim();
    }

    const progress = lesson.progress;
    const parsedState = parseProgressState(progress?.stateJson);
    const localAnchor = this.readLocalAnchor(lesson.id);

    const hasStarted =
      Boolean(progress && (progress.progressPercent > 0 || progress.lastSectionId)) ||
      parsedState.completedSections.length > 0 ||
      parsedState.studiedWords.length > 0 ||
      Object.keys(parsedState.quizAnswers).length > 0 ||
      parsedState.gapSolved.length > 0 ||
      parsedState.translationSolved.length > 0 ||
      parsedState.checklistDone.length > 0 ||
      Boolean(parsedState.lastAnchorId) ||
      Boolean(localAnchor);

    if (!hasStarted || progress?.isCompleted) {
      return null;
    }

    const savedAnchor = this.normalizeAnchorId(
      progress?.lastSectionId ?? parsedState.lastAnchorId ?? localAnchor,
      hb,
    );
    if (savedAnchor) {
      return savedAnchor;
    }

    // Fallback: resume at the first incomplete section/activity in the handbook
    if (hb) {
      const completedSet = new Set(parsedState.completedSections);
      const firstIncompleteSection = hb.sections.find((s) => !completedSet.has(s.id));
      if (firstIncompleteSection) {
        return `handbook-${firstIncompleteSection.id}`;
      }
      if (this.handbookHasGames() && !(parsedState.matchGameDone && parsedState.sentenceGameDone)) {
        return 'handbook-games';
      }
      if (this.handbookHasPractice()) {
        const gapsTotal = hb.practice?.gaps.length ?? 0;
        const trTotal = hb.practice?.translations.length ?? 0;
        if (parsedState.gapSolved.length < gapsTotal || parsedState.translationSolved.length < trTotal) {
          return 'handbook-practice';
        }
      }
      if (hb.quiz.length > 0 && Object.keys(parsedState.quizAnswers).length < hb.quiz.length) {
        return 'handbook-quiz';
      }
      if (hb.reviewLists.length > 0) {
        return 'handbook-review';
      }
      if (hb.mission) {
        return 'handbook-mission';
      }
    }

    return null;
  }

  private normalizeAnchorId(
    raw: string | null | undefined,
    hb: ReturnType<typeof parseHandbookJson>,
  ): string | null {
    if (!raw || raw.trim().length === 0) {
      return null;
    }
    const trimmed = raw.trim();
    if (trimmed.startsWith('handbook-')) {
      return trimmed;
    }
    if (hb?.sections.some((s) => s.id === trimmed)) {
      return `handbook-${trimmed}`;
    }
    return trimmed;
  }

  private schedulePositionSync(): void {
    if (this.positionSyncTimer !== null) {
      clearTimeout(this.positionSyncTimer);
    }
    this.positionSyncTimer = setTimeout(() => {
      this.positionSyncTimer = null;
      this.flushActiveDuration(this.activeLessonIdForTracking);
    }, 450);
  }

  private scheduleResumeScroll(anchorId: string, showBanner: boolean): void {
    if (this.resumeTimer !== null) {
      clearTimeout(this.resumeTimer);
    }
    this.suppressObserverUntil = Date.now() + 1200;
    this.resumeTimer = setTimeout(() => {
      const el = this.document.getElementById(anchorId);
      if (!el) return;
      this.activeOutlineId.set(anchorId);
      this.lastTrackedSectionId = anchorId;
      this.lastSentSectionId = anchorId;
      el.scrollIntoView({ behavior: 'auto', block: 'start' });
      if (showBanner) {
        this.resumedFromAnchor.set(anchorId);
      }
    }, 100);
  }

  private sectionObserverTimer: ReturnType<typeof setTimeout> | null = null;
  private isDestroyed = false;

  private scheduleSectionObserver(lessonId: string): void {
    if (this.sectionObserverTimer !== null) {
      clearTimeout(this.sectionObserverTimer);
      this.sectionObserverTimer = null;
    }
    this.sectionObserver?.disconnect();
    this.sectionObserver = null;

    const win = this.document.defaultView;
    if (!win || typeof win.IntersectionObserver === 'undefined') {
      return;
    }

    this.sectionObserverTimer = setTimeout(() => {
      this.sectionObserverTimer = null;
      if (this.isDestroyed || this.lessonId() !== lessonId) return;
      const targets = Array.from(this.document.querySelectorAll<HTMLElement>('[id^="handbook-"]'));
      if (targets.length === 0) return;

      const rootEl = this.document.getElementById('main-content');
      const useMainRoot = Boolean(rootEl && rootEl.scrollHeight > rootEl.clientHeight);

      this.sectionObserver = new win.IntersectionObserver(
        (entries) => {
          if (!this.userHasScrolled || Date.now() < this.suppressObserverUntil) {
            return;
          }
          const visible = entries
            .filter((e) => e.isIntersecting && e.target.id)
            .sort((a, b) => a.boundingClientRect.top - b.boundingClientRect.top);
          if (visible.length > 0) {
            const topId = visible[0].target.id;
            this.activeOutlineId.set(topId);
            this.recordCurrentAnchor(topId);
          }
        },
        {
          root: useMainRoot ? rootEl : null,
          rootMargin: '-12% 0px -65% 0px',
          threshold: 0,
        },
      );

      for (const el of targets) {
        this.sectionObserver.observe(el);
      }
    }, 150);
  }
}
