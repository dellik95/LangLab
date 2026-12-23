import { Component, computed, effect, inject, linkedSignal, untracked } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { lessonData } from './lesson-data';
import { LessonReport } from './lesson-report';
import { LessonViewport } from './lesson-viewport';
import {
  detectBlockKind,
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
  UiIcon,
  UiLink,
  UiStateBox,
} from '../../shared/ui';
import { TargetLangDirective } from '../../shared/ui/target-text/target-text';
import { UiInteractiveText } from '../../shared/ui/word-popover/ui-interactive-text';
import { UiLessonHandbook } from '../../shared/ui/lesson-handbook/ui-lesson-handbook';
import { UiSpeakButton } from '../../shared/ui/speak-button/ui-speak-button';

@Component({
  selector: 'll-lesson-player-page',
  host: { '[attr.data-lesson-version]': 'lesson()?.lessonVersion' },
  imports: [
    LessonReader,
    LessonReport,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    TargetLangDirective,
    UiInteractiveText,
    UiLessonHandbook,
    UiLink,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './lesson-player-page.html',
})
export class LessonPlayerPage {
  private readonly route = inject(ActivatedRoute);
  protected readonly offlineStorage = inject(OfflineStorageService);
  private readonly i18n = inject(I18nStore);
  protected readonly lessonId = toSignal(
    this.route.paramMap.pipe(map((params) => params.get('id') ?? '')),
    { initialValue: this.route.snapshot.paramMap.get('id') ?? '' },
  );

  private readonly routeFragment = toSignal(this.route.fragment, {
    initialValue: this.route.snapshot.fragment,
  });

  protected readonly data = lessonData(this.lessonId);
  protected readonly lessonResource = this.data.lesson;
  protected readonly lessonLexemes = computed(() => this.data.lexemes.hasValue() ? this.data.lexemes.value() : []);
  protected readonly savingLexemeId = this.data.saving;
  protected readonly saveLexemeToDictionary = this.data.save;
  private readonly result = computed(() => this.lessonResource.hasValue() ? this.lessonResource.value() : null);
  protected readonly loadedFromOfflineCache = computed(() => this.result()?.cached);
  protected readonly lesson = computed(() => this.result()?.item ?? null);
  protected readonly attempt = computed(() => this.result()?.attempt);
  protected readonly showIssueForm = linkedSignal({ source: this.lesson, computation: () => false });
  protected readonly viewport = new LessonViewport();
  protected readonly handbook = computed(() => parseHandbookJson(this.lesson()?.contentJson, this.i18n.locale()));
  private readonly live = linkedSignal<unknown, LessonProgressChangeEvent | null>({
    source: this.lesson, computation: () => null,
  });
  protected readonly liveLessonPercent = computed(() => {
    const current = this.live() ?? this.lesson()?.progress;
    return current?.isCompleted ? 100 : current?.progressPercent ?? 0;
  });
  protected readonly liveLessonState = computed<LessonProgressState>(() =>
    parseProgressState(this.live()?.stateJson ?? this.lesson()?.progress?.stateJson));

  protected readonly completedSectionIds = computed(
    () => new Set(this.liveLessonState().completedSections),
  );

  protected readonly navigableSections = computed(() => {
    const hb = this.handbook();
    if (!hb) return [];
    return hb.sections.filter(
      (sec) => sec.title.trim().length > 0 || sec.layout?.surface !== 'flat',
    );
  });

  protected readonly visibleBlocks = computed(() => {
    const hb = this.handbook();
    if (!hb) return [];
    return hb.sections.flatMap((sec) =>
      sec.blocks.filter((blk) => !blk.behavior?.hiddenInStudentView),
    );
  });

  protected readonly flashcards = computed(() => {
    const hb = this.handbook();
    if (!hb) return [];
    const gamesBlk = this.visibleBlocks().find((b) => detectBlockKind(b) === 'games');
    if (gamesBlk && gamesBlk.games?.showFlashcards === false) return [];
    return handbookFlashcards(hb);
  });

  protected readonly flashcardsCompleted = computed(() => {
    const cards = this.flashcards();
    const studied = new Set(this.liveLessonState().studiedWords);
    return cards.length > 0 && cards.every((card) => studied.has(card.target));
  });

  protected readonly handbookHasGames = computed(() =>
    this.visibleBlocks().some((b) => detectBlockKind(b) === 'games') && this.flashcards().length > 0,
  );

  protected readonly handbookHasPractice = computed(() =>
    this.visibleBlocks().some((b) => {
      if (detectBlockKind(b) !== 'practice' || !b.practice) return false;
      const p = b.practice;
      return p.words.length > 0 || p.gaps.length > 0 || p.translations.length > 0;
    }),
  );

  protected readonly handbookQuizCount = computed(() =>
    this.visibleBlocks().reduce(
      (sum, b) => (detectBlockKind(b) === 'quiz' ? sum + (b.quiz?.length ?? 0) : sum),
      0,
    ),
  );

  protected readonly handbookHasReviewLists = computed(() =>
    this.visibleBlocks().some(
      (b) => detectBlockKind(b) === 'review-list' && (b.reviewList?.items.length ?? 0) > 0,
    ),
  );

  protected readonly handbookHasMission = computed(() =>
    this.visibleBlocks().some((b) => detectBlockKind(b) === 'mission' && Boolean(b.mission)),
  );

  protected readonly handbookHasTrueFalse = computed(() =>
    this.visibleBlocks().some((b) => detectBlockKind(b) === 'true-false' && (b.trueFalse?.length ?? 0) > 0),
  );

  protected readonly handbookHasCategorize = computed(() =>
    this.visibleBlocks().some((b) => detectBlockKind(b) === 'categorize' && Boolean(b.categorize)),
  );

  protected readonly handbookHasListening = computed(() =>
    this.visibleBlocks().some((b) => detectBlockKind(b) === 'listening' && Boolean(b.listening)),
  );

  protected readonly handbookQuizAnsweredCount = computed(() => {
    const answers = this.liveLessonState().quizAnswers;
    return Object.keys(answers).length;
  });

  protected readonly completedLessonIds = computed(() => {
    const serverIds = this.lesson()?.completedLessonIds ?? [];
    const merged = new Set<string>(serverIds);
    const current = this.live() ?? this.lesson()?.progress;
    if (current?.isCompleted) merged.add(this.lessonId());
    else if (current) merged.delete(this.lessonId());
    return merged;
  });

  protected readonly totalSyllabusLessons = computed(() =>
    (this.lesson()?.syllabus ?? []).reduce((sum, m) => sum + m.lessons.length, 0),
  );

  constructor() {
    effect(onCleanup => {
      const current = this.result();
      const fragment = this.routeFragment();
      const handbook = this.handbook();
      if (!current) return;
      untracked(() => this.viewport.attach(current.attempt, current.item, handbook, fragment));
      onCleanup(() => untracked(() => this.viewport.detach()));
    });
  }

  protected isLessonCompleted(id: string): boolean {
    return this.completedLessonIds().has(id);
  }

  protected onProgressChange(event: LessonProgressChangeEvent): void {
    const attempt = this.attempt();
    if (!attempt || attempt.owner.lessonId !== this.lessonId() || attempt.status() === 'conflict') return;
    this.live.set(event);
    const { lastSectionId, seconds } = this.viewport.capture(event.lastSectionId);
    attempt.change({ ...event, lastSectionId }, seconds);
  }
}
