import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiIcon } from '../icon/ui-icon';
import type { FlashcardItem } from '../flashcard-deck/ui-flashcard-deck';
import { normalizeAnswer } from '../lesson-handbook/handbook.models';

interface LearnCardState {
  readonly id: number;
  readonly target: string;
  readonly translation: string;
  readonly stage: 0 | 1 | 2; // 0 = multiple-choice, 1 = type-in recall, 2 = mastered
  readonly misses: number;
}

const MAX_ROUND_CARDS = 8;
const SPANISH_CHARS = ['á', 'é', 'í', 'ó', 'ú', 'ü', 'ñ', '¿', '¡'] as const;

function buildInitialDeck(cards: readonly FlashcardItem[]): readonly LearnCardState[] {
  const seen = new Set<string>();
  const deck: LearnCardState[] = [];
  for (const card of cards) {
    const target = card.target.trim();
    const translation = card.translation.trim();
    if (!target || !translation) continue;
    const key = target.toLowerCase();
    if (seen.has(key)) continue;
    seen.add(key);
    deck.push({ id: deck.length, target, translation, stage: 0, misses: 0 });
    if (deck.length >= MAX_ROUND_CARDS) break;
  }
  return deck;
}

@Component({
  selector: 'll-quizlet-learn',
  imports: [TranslatePipe, UiBadge, UiButton, UiIcon],
  template: `
    @if (deck().length >= 2) {
      @let card = currentCard();
      <div class="space-y-4">
        <!-- Header progress bar -->
        <div class="space-y-2">
          <div class="flex flex-wrap items-center justify-between gap-2 text-xs">
            <div class="flex flex-wrap items-center gap-2">
              <ll-badge [tone]="masteredCount() === deck().length ? 'success' : 'primary'">
                {{ 'lesson.quizletMastered' | t: { done: masteredCount(), total: deck().length } }}
              </ll-badge>
              @if (answeredCount() > 0) {
                <ll-badge tone="neutral">
                  {{ 'lesson.quizletAccuracy' | t: { percent: accuracyPercent() } }}
                </ll-badge>
              }
            </div>
            <div class="flex items-center gap-1.5">
              @if (card && card.stage === 0) {
                <ll-button size="sm" variant="ghost" (clicked)="toggleDirection()">
                  <ll-icon name="swap" [size]="12" />
                  {{ reverseDirection() ? ('lesson.quizletDirBack' | t) : ('lesson.quizletDirFront' | t) }}
                </ll-button>
              }
              <ll-button size="sm" variant="ghost" (clicked)="restart()">
                <ll-icon name="rotate-ccw" [size]="12" />
                {{ 'lesson.playAgain' | t }}
              </ll-button>
            </div>
          </div>
          <div
            class="h-2 w-full overflow-hidden rounded-full bg-[var(--color-surface-canvas)] border border-[var(--color-border)]"
            role="progressbar"
            [attr.aria-valuenow]="progressPercent()"
            aria-valuemin="0"
            aria-valuemax="100"
          >
            <div
              class="h-full rounded-full bg-[var(--color-primary)] transition-all duration-300"
              [style.width.%]="progressPercent()"
            ></div>
          </div>
        </div>

        @if (!finished() && card) {
          <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-4 sm:p-5 space-y-4">
            <!-- Stage pill + audio -->
            <div class="flex flex-wrap items-center justify-between gap-2">
              <ll-badge [tone]="card.stage === 0 ? 'primary' : 'warm'">
                {{ card.stage === 0 ? ('lesson.quizletStageMcq' | t) : ('lesson.quizletStageWrite' | t) }}
              </ll-badge>
              <ll-button size="sm" variant="ghost" (clicked)="speakRequested.emit(card.target)">
                <ll-icon [name]="speakingText() === card.target ? 'square' : 'volume'" [size]="14" />
                {{ 'lesson.listen' | t }}
              </ll-button>
            </div>

            <!-- Prompt -->
            <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-4 py-5 text-center space-y-1.5">
              <p class="text-[11px] font-bold uppercase tracking-wider text-[var(--color-text-muted)]">
                {{ card.stage === 1 || reverseDirection() ? ('lesson.flashcardBack' | t) : ('lesson.flashcardFront' | t) }}
              </p>
              <p
                class="text-lg sm:text-xl font-extrabold text-[var(--color-text-primary)] leading-snug"
                [attr.lang]="card.stage === 0 && !reverseDirection() ? targetLanguage() : null"
              >
                {{ card.stage === 1 || reverseDirection() ? card.translation : card.target }}
              </p>
            </div>

            <!-- Stage 0: Multiple Choice -->
            @if (card.stage === 0) {
              <div class="grid gap-2 sm:grid-cols-2">
                @for (opt of mcqOptions(); track opt; let idx = $index) {
                  @let isPicked = selectedOption() === opt;
                  @let isCorrect = opt === expectedMcqAnswer();
                  <button
                    type="button"
                    (click)="chooseOption(opt)"
                    [disabled]="feedback() !== null"
                    [attr.lang]="reverseDirection() ? targetLanguage() : null"
                    class="flex items-start gap-2.5 rounded-xl border px-3.5 py-3 text-left text-xs sm:text-sm font-semibold transition-all cursor-pointer disabled:cursor-default"
                    [class.border-[var(--color-success)]]="feedback() !== null && isCorrect"
                    [class.bg-[var(--color-success-soft)]]="feedback() !== null && isCorrect"
                    [class.text-[var(--color-success)]]="feedback() !== null && isCorrect"
                    [class.border-[var(--color-danger)]]="feedback() !== null && isPicked && !isCorrect"
                    [class.bg-[var(--color-danger-soft)]]="feedback() !== null && isPicked && !isCorrect"
                    [class.text-[var(--color-danger)]]="feedback() !== null && isPicked && !isCorrect"
                    [class.border-[var(--color-border)]]="feedback() === null || (!isCorrect && !isPicked)"
                    [class.bg-[var(--color-surface-card)]]="feedback() === null || (!isCorrect && !isPicked)"
                    [class.text-[var(--color-text-primary)]]="feedback() === null || (!isCorrect && !isPicked)"
                    [class.hover:border-[var(--color-primary)]]="feedback() === null"
                  >
                    <span class="inline-flex h-5 w-5 shrink-0 items-center justify-center rounded-md border border-current/25 text-[11px] font-extrabold opacity-75">
                      {{ idx + 1 }}
                    </span>
                    <span class="leading-snug">{{ opt }}</span>
                  </button>
                }
              </div>
            } @else {
              <!-- Stage 1: Active Recall Write -->
              <div class="space-y-3">
                <div class="flex flex-col sm:flex-row gap-2">
                  <input
                    type="text"
                    [value]="typedAnswer()"
                    (input)="onType($event)"
                    (keydown.enter)="onEnter()"
                    [disabled]="feedback() !== null"
                    [attr.lang]="targetLanguage()"
                    [placeholder]="'lesson.quizletTypePlaceholder' | t"
                    autocomplete="off"
                    autocapitalize="off"
                    spellcheck="false"
                    class="w-full flex-1 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2.5 text-sm font-semibold text-[var(--color-text-primary)] placeholder:text-[var(--color-text-muted)] focus:border-[var(--color-primary)] focus:outline-none disabled:opacity-75"
                  />
                  @if (feedback() === null) {
                    <div class="flex items-center gap-2 shrink-0">
                      <ll-button size="sm" variant="primary" (clicked)="submitTyped()" [disabled]="typedAnswer().trim().length === 0">
                        {{ 'lesson.checkAnswer' | t }}
                      </ll-button>
                      <ll-button size="sm" variant="ghost" (clicked)="revealAnswer()">
                        {{ 'lesson.quizletDontKnow' | t }}
                      </ll-button>
                    </div>
                  }
                </div>

                @if (feedback() === null && targetLanguage() === 'es') {
                  <div class="flex flex-wrap items-center gap-1.5" [attr.aria-label]="'lesson.quizletCharPalette' | t">
                    @for (ch of spanishChars; track ch) {
                      <button
                        type="button"
                        (click)="insertChar(ch)"
                        class="inline-flex h-8 min-w-[32px] items-center justify-center rounded-lg border border-[var(--color-border)] bg-[var(--color-surface-card)] px-2 text-xs font-extrabold text-[var(--color-text-primary)] hover:border-[var(--color-primary)] hover:bg-[var(--color-primary-soft)]/40 cursor-pointer"
                      >
                        {{ ch }}
                      </button>
                    }
                  </div>
                }
              </div>
            }

            <!-- Feedback bar -->
            @if (feedback(); as fb) {
              <div
                aria-live="polite"
                class="flex flex-wrap items-center justify-between gap-3 rounded-xl border px-3.5 py-3 text-xs sm:text-sm"
                [class.border-[var(--color-success)]/50]="fb.correct"
                [class.bg-[var(--color-success-soft)]/50]="fb.correct"
                [class.border-[var(--color-danger)]/50]="!fb.correct"
                [class.bg-[var(--color-danger-soft)]/40]="!fb.correct"
              >
                <div class="space-y-0.5">
                  <p class="font-extrabold" [class.text-[var(--color-success)]]="fb.correct" [class.text-[var(--color-danger)]]="!fb.correct">
                    {{ fb.correct ? ('lesson.quizletCorrect' | t) : ('lesson.quizletStudyAgain' | t) }}
                  </p>
                  @if (!fb.correct) {
                    <p class="text-[var(--color-text-primary)]">
                      {{ 'lesson.quizletCorrectAnswerLabel' | t }}:
                      <strong [attr.lang]="targetLanguage()">{{ card.target }}</strong>
                      — {{ card.translation }}
                    </p>
                  }
                </div>
                <div class="flex items-center gap-2">
                  @if (!fb.correct && card.stage === 1 && typedAnswer().trim().length > 0) {
                    <ll-button size="sm" variant="ghost" (clicked)="overrideAsCorrect()">
                      {{ 'lesson.quizletOverrideCorrect' | t }}
                    </ll-button>
                  }
                  <ll-button size="sm" variant="primary" (clicked)="advance()">
                    {{ 'common.next' | t }} →
                  </ll-button>
                </div>
              </div>
            }
          </div>
        } @else {
          <!-- Completion celebration -->
          <div class="rounded-2xl border border-[var(--color-success)]/45 bg-[var(--color-success-soft)]/45 p-5 text-center space-y-3">
            <p class="text-base sm:text-lg font-extrabold text-[var(--color-success)]">
              🎉 {{ 'lesson.quizletAllMastered' | t: { count: deck().length } }}
            </p>
            <p class="text-xs sm:text-sm text-[var(--color-text-secondary)]">
              {{ 'lesson.quizletSummaryLine' | t: { accuracy: accuracyPercent(), rounds: answeredCount() } }}
            </p>
            @if (missedCards().length > 0) {
              <div class="mx-auto max-w-md rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-3 text-left space-y-1.5">
                <p class="text-[11px] font-bold uppercase tracking-wider text-[var(--color-text-muted)]">
                  {{ 'lesson.quizletTrickyCards' | t }}
                </p>
                @for (item of missedCards(); track item.id) {
                  <div class="flex items-center justify-between gap-2 text-xs">
                    <span class="font-bold text-[var(--color-text-primary)]" [attr.lang]="targetLanguage()">{{ item.target }}</span>
                    <span class="text-[var(--color-text-secondary)]">{{ item.translation }}</span>
                  </div>
                }
              </div>
            }
            <ll-button size="sm" variant="primary" (clicked)="restart()">
              <ll-icon name="rotate-ccw" [size]="12" />
              {{ 'lesson.playAgain' | t }}
            </ll-button>
          </div>
        }
      </div>
    }
  `,
})
export class UiQuizletLearn {
  readonly cards = input.required<readonly FlashcardItem[]>();
  readonly targetLanguage = input<string>('es');
  readonly speakingText = input<string | null>(null);

  readonly wordStudied = output<string>();
  readonly speakRequested = output<string>();

  protected readonly spanishChars = SPANISH_CHARS;
  protected readonly reverseDirection = signal(false);

  protected readonly deck = linkedSignal<readonly FlashcardItem[], readonly LearnCardState[]>({
    source: this.cards,
    computation: (items) => buildInitialDeck(items),
  });

  protected readonly queue = linkedSignal<readonly FlashcardItem[], readonly number[]>({
    source: this.cards,
    computation: (items) => buildInitialDeck(items).map((c) => c.id),
  });

  protected readonly selectedOption = signal<string | null>(null);
  protected readonly typedAnswer = signal('');
  protected readonly feedback = signal<{ readonly correct: boolean } | null>(null);
  protected readonly answeredCount = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly correctCount = linkedSignal({ source: this.cards, computation: () => 0 });

  protected readonly currentCard = computed<LearnCardState | null>(() => {
    const q = this.queue();
    if (q.length === 0) return null;
    const id = q[0];
    return this.deck().find((c) => c.id === id) ?? null;
  });

  protected readonly masteredCount = computed(
    () => this.deck().filter((c) => c.stage === 2).length,
  );

  protected readonly progressPercent = computed(() => {
    const totalSteps = this.deck().length * 2;
    if (totalSteps === 0) return 0;
    const doneSteps = this.deck().reduce((sum, c) => sum + c.stage, 0);
    return Math.round((doneSteps / totalSteps) * 100);
  });

  protected readonly accuracyPercent = computed(() => {
    const total = this.answeredCount();
    return total === 0 ? 100 : Math.round((this.correctCount() / total) * 100);
  });

  protected readonly finished = computed(
    () => this.deck().length > 0 && this.queue().length === 0,
  );

  protected readonly missedCards = computed(
    () => this.deck().filter((c) => c.misses > 0),
  );

  protected readonly expectedMcqAnswer = computed(() => {
    const card = this.currentCard();
    if (!card) return '';
    return this.reverseDirection() ? card.target : card.translation;
  });

  protected readonly mcqOptions = computed<readonly string[]>(() => {
    const card = this.currentCard();
    if (!card || card.stage !== 0) return [];
    const reverse = this.reverseDirection();
    const expected = reverse ? card.target : card.translation;
    const pool = this.cards()
      .map((c) => (reverse ? c.target.trim() : c.translation.trim()))
      .filter((v) => v.length > 0 && v !== expected);
    const uniqueDistractors = Array.from(new Set(pool))
      .sort((a, b) => ((a.length * 7 + card.id * 13) % 29) - ((b.length * 7 + card.id * 13) % 29))
      .slice(0, 3);
    const opts = [expected, ...uniqueDistractors];
    const shift = (card.id * 3 + card.misses + expected.length) % opts.length;
    return [...opts.slice(shift), ...opts.slice(0, shift)];
  });

  protected toggleDirection(): void {
    if (this.feedback() !== null) return;
    this.reverseDirection.update((v) => !v);
  }

  protected chooseOption(option: string): void {
    if (this.feedback() !== null) return;
    this.selectedOption.set(option);
    const correct = option === this.expectedMcqAnswer();
    this.recordOutcome(correct);
  }

  protected onType(event: Event): void {
    this.typedAnswer.set((event.target as HTMLInputElement).value);
  }

  protected insertChar(ch: string): void {
    this.typedAnswer.update((v) => v + ch);
  }

  protected onEnter(): void {
    if (this.feedback() !== null) {
      this.advance();
    } else if (this.typedAnswer().trim().length > 0) {
      this.submitTyped();
    }
  }

  protected submitTyped(): void {
    const card = this.currentCard();
    if (!card || this.feedback() !== null) return;
    const correct = normalizeAnswer(this.typedAnswer()) === normalizeAnswer(card.target);
    this.recordOutcome(correct);
  }

  protected revealAnswer(): void {
    if (this.feedback() !== null) return;
    this.recordOutcome(false);
  }

  protected overrideAsCorrect(): void {
    const card = this.currentCard();
    const fb = this.feedback();
    if (!card || !fb || fb.correct) return;
    this.correctCount.update((c) => c + 1);
    this.feedback.set({ correct: true });
    this.deck.update((items) =>
      items.map((item) => (item.id === card.id ? { ...item, misses: Math.max(0, item.misses - 1) } : item)),
    );
  }

  private recordOutcome(correct: boolean): void {
    const card = this.currentCard();
    if (!card) return;
    this.answeredCount.update((n) => n + 1);
    if (correct) {
      this.correctCount.update((n) => n + 1);
    } else {
      this.deck.update((items) =>
        items.map((item) => (item.id === card.id ? { ...item, misses: item.misses + 1 } : item)),
      );
    }
    this.feedback.set({ correct });
  }

  protected advance(): void {
    const card = this.currentCard();
    const fb = this.feedback();
    if (!card || !fb) return;

    const rest = this.queue().slice(1);
    if (fb.correct) {
      const nextStage: 0 | 1 | 2 = card.stage === 0 ? 1 : 2;
      this.deck.update((items) =>
        items.map((item) => (item.id === card.id ? { ...item, stage: nextStage } : item)),
      );
      if (nextStage === 2) {
        this.wordStudied.emit(card.target);
        this.queue.set(rest);
      } else {
        // Re-queue for Stage 1 (type-in recall) near the end so other cards come first
        const insertAt = Math.min(rest.length, 3);
        this.queue.set([...rest.slice(0, insertAt), card.id, ...rest.slice(insertAt)]);
      }
    } else {
      // Missed card stays at its current stage and comes back soon (2 cards later)
      const insertAt = Math.min(rest.length, 2);
      this.queue.set([...rest.slice(0, insertAt), card.id, ...rest.slice(insertAt)]);
    }

    this.selectedOption.set(null);
    this.typedAnswer.set('');
    this.feedback.set(null);
  }

  protected restart(): void {
    const fresh = buildInitialDeck(this.cards());
    this.deck.set(fresh);
    this.queue.set(fresh.map((c) => c.id));
    this.selectedOption.set(null);
    this.typedAnswer.set('');
    this.feedback.set(null);
    this.answeredCount.set(0);
    this.correctCount.set(0);
  }
}
