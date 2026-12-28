import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiIcon } from '../icon/ui-icon';
import type { FlashcardItem } from '../flashcard-deck/ui-flashcard-deck';

interface BlitzRound {
  readonly id: number;
  readonly target: string;
  readonly trueTranslation: string;
  readonly shownTranslation: string;
  readonly isMatch: boolean;
}

const MAX_ROUNDS = 10;
const INITIAL_LIVES = 3;

function buildBlitzRounds(cards: readonly FlashcardItem[], seed: number): readonly BlitzRound[] {
  const clean: { target: string; translation: string }[] = [];
  const seen = new Set<string>();
  for (const c of cards) {
    const target = c.target.trim();
    const translation = c.translation.trim();
    if (!target || !translation) continue;
    const key = target.toLowerCase();
    if (seen.has(key)) continue;
    seen.add(key);
    clean.push({ target, translation });
  }
  if (clean.length < 3) return [];

  const ordered = [...clean].sort((a, b) => {
    const ha = (a.target.length * 19 + a.translation.length * 11 + seed * 29) % 97;
    const hb = (b.target.length * 19 + b.translation.length * 11 + seed * 29) % 97;
    return ha - hb;
  });

  const selected = ordered.slice(0, MAX_ROUNDS);
  return selected.map((card, idx) => {
    const isMatch = (idx + seed) % 2 === 0;
    let shownTranslation = card.translation;
    if (!isMatch) {
      const distractors = clean.filter((other) => other.translation !== card.translation);
      const pick = distractors[(idx * 3 + seed) % distractors.length];
      shownTranslation = pick ? pick.translation : card.translation;
    }
    return {
      id: idx,
      target: card.target,
      trueTranslation: card.translation,
      shownTranslation,
      isMatch: shownTranslation === card.translation,
    };
  });
}

@Component({
  selector: 'll-card-speed-blitz',
  imports: [TranslatePipe, UiBadge, UiButton, UiIcon],
  template: `
    @if (rounds().length >= 3) {
      @let round = currentRound();
      <div class="space-y-4">
        <!-- Top HUD -->
        <div class="flex flex-wrap items-center justify-between gap-2 text-xs">
          <div class="flex flex-wrap items-center gap-2">
            <ll-badge tone="primary">{{ Math.min(index() + 1, rounds().length) }} / {{ rounds().length }}</ll-badge>
            <ll-badge [tone]="score() === rounds().length ? 'success' : 'neutral'">
              ✓ {{ score() }}
            </ll-badge>
            @if (streak() >= 2) {
              <ll-badge tone="warm">🔥 {{ streak() }}</ll-badge>
            }
            <span class="inline-flex items-center gap-0.5 text-sm" [attr.aria-label]="'lesson.blitzLivesAria' | t: { lives: lives() }">
              @for (slot of heartSlots; track slot) {
                <span [class.opacity-25]="slot >= lives()" aria-hidden="true">❤️</span>
              }
            </span>
          </div>
          <ll-button size="sm" variant="ghost" (clicked)="restart()">
            <ll-icon name="rotate-ccw" [size]="12" />
            {{ 'lesson.playAgain' | t }}
          </ll-button>
        </div>

        @if (!finished() && round) {
          <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-4 sm:p-5 space-y-4">
            <div class="flex items-center justify-between gap-2">
              <p class="text-xs font-semibold text-[var(--color-text-secondary)]">
                {{ 'lesson.blitzPrompt' | t }}
              </p>
              <ll-button size="sm" variant="ghost" (clicked)="speakRequested.emit(round.target)">
                <ll-icon [name]="speakingText() === round.target ? 'square' : 'volume'" [size]="14" />
                {{ 'lesson.listen' | t }}
              </ll-button>
            </div>

            <!-- Proposed pair -->
            <div class="grid gap-2.5 sm:grid-cols-2">
              <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 text-center space-y-1">
                <p class="text-[11px] font-bold uppercase tracking-wider text-[var(--color-text-muted)]">
                  {{ 'lesson.flashcardFront' | t }}
                </p>
                <p class="text-base sm:text-lg font-extrabold text-[var(--color-text-primary)]" [attr.lang]="targetLanguage()">
                  {{ round.target }}
                </p>
              </div>
              <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 text-center space-y-1">
                <p class="text-[11px] font-bold uppercase tracking-wider text-[var(--color-text-muted)]">
                  {{ 'lesson.flashcardBack' | t }}
                </p>
                <p class="text-base sm:text-lg font-extrabold text-[var(--color-text-primary)]">
                  {{ round.shownTranslation }}
                </p>
              </div>
            </div>

            <!-- True / False buttons -->
            <div class="grid grid-cols-2 gap-3">
              <button
                type="button"
                (click)="answer(true)"
                [disabled]="lastResult() !== null"
                class="flex items-center justify-center gap-2 rounded-2xl border-2 px-4 py-3 text-sm font-extrabold transition-all cursor-pointer disabled:cursor-default"
                [class.border-[var(--color-success)]]="lastResult() === null || round.isMatch"
                [class.bg-[var(--color-success-soft)]]="lastResult() !== null && round.isMatch"
                [class.text-[var(--color-success)]]="lastResult() === null || round.isMatch"
                [class.border-[var(--color-border)]]="lastResult() !== null && !round.isMatch"
                [class.opacity-50]="lastResult() !== null && !round.isMatch"
                [class.hover:bg-[var(--color-success-soft)]/60]="lastResult() === null"
              >
                <ll-icon name="check-circle" [size]="18" />
                {{ 'lesson.blitzTrueBtn' | t }}
              </button>
              <button
                type="button"
                (click)="answer(false)"
                [disabled]="lastResult() !== null"
                class="flex items-center justify-center gap-2 rounded-2xl border-2 px-4 py-3 text-sm font-extrabold transition-all cursor-pointer disabled:cursor-default"
                [class.border-[var(--color-danger)]]="lastResult() === null || !round.isMatch"
                [class.bg-[var(--color-danger-soft)]]="lastResult() !== null && !round.isMatch"
                [class.text-[var(--color-danger)]]="lastResult() === null || !round.isMatch"
                [class.border-[var(--color-border)]]="lastResult() !== null && round.isMatch"
                [class.opacity-50]="lastResult() !== null && round.isMatch"
                [class.hover:bg-[var(--color-danger-soft)]/50]="lastResult() === null"
              >
                <ll-icon name="x-circle" [size]="18" />
                {{ 'lesson.blitzFalseBtn' | t }}
              </button>
            </div>

            @if (lastResult(); as res) {
              <div
                aria-live="polite"
                class="flex flex-wrap items-center justify-between gap-3 rounded-xl border px-3.5 py-3 text-xs sm:text-sm"
                [class.border-[var(--color-success)]/50]="res.correct"
                [class.bg-[var(--color-success-soft)]/50]="res.correct"
                [class.border-[var(--color-danger)]/50]="!res.correct"
                [class.bg-[var(--color-danger-soft)]/40]="!res.correct"
              >
                <div class="space-y-0.5">
                  <p class="font-extrabold" [class.text-[var(--color-success)]]="res.correct" [class.text-[var(--color-danger)]]="!res.correct">
                    {{ res.correct ? ('lesson.quizletCorrect' | t) : ('lesson.blitzWrong' | t) }}
                  </p>
                  @if (!round.isMatch || !res.correct) {
                    <p class="text-[var(--color-text-primary)]">
                      <strong [attr.lang]="targetLanguage()">{{ round.target }}</strong> = {{ round.trueTranslation }}
                    </p>
                  }
                </div>
                <ll-button size="sm" variant="primary" (clicked)="next()">
                  {{ index() + 1 < rounds().length && lives() > 0 ? ('common.next' | t) : ('builder.gameFinishBtn' | t) }} →
                </ll-button>
              </div>
            }
          </div>
        } @else {
          <div
            aria-live="polite"
            class="rounded-2xl border p-5 text-center space-y-3"
            [class.border-[var(--color-success)]/45]="lives() > 0"
            [class.bg-[var(--color-success-soft)]/45]="lives() > 0"
            [class.border-[var(--color-primary)]/40]="lives() === 0"
            [class.bg-[var(--color-primary-soft)]/30]="lives() === 0"
          >
            <p class="text-base sm:text-lg font-extrabold text-[var(--color-text-primary)]">
              {{ lives() > 0 ? '🔥' : '💪' }}
              {{ 'lesson.blitzFinished' | t: { score: score(), total: rounds().length } }}
            </p>
            <p class="text-xs text-[var(--color-text-secondary)]">
              {{ 'lesson.blitzBestStreak' | t: { streak: bestStreak() } }}
            </p>
            @if (missedRounds().length > 0) {
              <div class="mx-auto max-w-md rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-3 text-left space-y-1.5">
                <p class="text-[11px] font-bold uppercase tracking-wider text-[var(--color-text-muted)]">
                  {{ 'lesson.quizletTrickyCards' | t }}
                </p>
                @for (item of missedRounds(); track item.id) {
                  <div class="flex items-center justify-between gap-2 text-xs">
                    <span class="font-bold text-[var(--color-text-primary)]" [attr.lang]="targetLanguage()">{{ item.target }}</span>
                    <span class="text-[var(--color-text-secondary)]">{{ item.trueTranslation }}</span>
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
export class UiCardSpeedBlitz {
  readonly cards = input.required<readonly FlashcardItem[]>();
  readonly targetLanguage = input<string>('es');
  readonly speakingText = input<string | null>(null);

  readonly wordStudied = output<string>();
  readonly speakRequested = output<string>();

  protected readonly Math = Math;
  protected readonly heartSlots = [0, 1, 2] as const;

  private readonly seed = signal(1);
  protected readonly rounds = computed(() => buildBlitzRounds(this.cards(), this.seed()));
  protected readonly index = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly score = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly streak = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly bestStreak = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly lives = linkedSignal({ source: this.cards, computation: () => INITIAL_LIVES });
  protected readonly finished = linkedSignal({ source: this.cards, computation: () => false });
  protected readonly lastResult = signal<{ readonly correct: boolean } | null>(null);
  protected readonly missedRounds = linkedSignal<readonly FlashcardItem[], readonly BlitzRound[]>({
    source: this.cards,
    computation: () => [],
  });

  protected readonly currentRound = computed(() => this.rounds()[this.index()] ?? null);

  protected answer(playerSaysTrue: boolean): void {
    const round = this.currentRound();
    if (!round || this.lastResult() !== null) return;
    const correct = playerSaysTrue === round.isMatch;
    if (correct) {
      this.score.update((s) => s + 1);
      this.streak.update((st) => {
        const next = st + 1;
        if (next > this.bestStreak()) this.bestStreak.set(next);
        return next;
      });
      this.wordStudied.emit(round.target);
    } else {
      this.streak.set(0);
      this.lives.update((l) => Math.max(0, l - 1));
      this.missedRounds.update((list) => [...list, round]);
    }
    this.lastResult.set({ correct });
  }

  protected next(): void {
    this.lastResult.set(null);
    if (this.lives() <= 0 || this.index() + 1 >= this.rounds().length) {
      this.finished.set(true);
    } else {
      this.index.update((i) => i + 1);
    }
  }

  protected restart(): void {
    this.seed.update((s) => s + 1);
    this.index.set(0);
    this.score.set(0);
    this.streak.set(0);
    this.bestStreak.set(0);
    this.lives.set(INITIAL_LIVES);
    this.finished.set(false);
    this.lastResult.set(null);
    this.missedRounds.set([]);
  }
}
