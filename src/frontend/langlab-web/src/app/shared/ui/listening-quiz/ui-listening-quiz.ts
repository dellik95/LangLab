import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiIcon } from '../icon/ui-icon';
import type { HandbookExample } from '../lesson-handbook/handbook.models';

interface ListeningRound {
  readonly target: string;
  readonly correct: string;
  readonly options: readonly string[];
}

function buildRounds(cards: readonly HandbookExample[]): readonly ListeningRound[] {
  const usable = cards.filter((c) => c.target.trim().length > 0 && c.translation.trim().length > 0);
  if (usable.length < 3) return [];
  const pool = usable.slice(0, 6);
  return pool.map((card, idx) => {
    const distractors = usable
      .filter((other) => other.translation !== card.translation)
      .sort((a, b) => ((a.target.length + idx * 7) % 11) - ((b.target.length + idx * 5) % 11))
      .slice(0, 3)
      .map((d) => d.translation);
    const options = [card.translation, ...distractors];
    // Deterministic rotation so options aren't always index 0
    const shift = (idx * 3 + card.target.length) % options.length;
    const rotated = [...options.slice(shift), ...options.slice(0, shift)];
    return { target: card.target, correct: card.translation, options: rotated };
  });
}

@Component({
  selector: 'll-listening-quiz',
  imports: [TranslatePipe, UiBadge, UiButton, UiIcon],
  template: `
    @if (rounds().length > 0) {
      @let round = currentRound();
      <div class="space-y-3.5">
        <div class="flex flex-wrap items-center justify-between gap-2 text-xs">
          <div class="flex items-center gap-2">
            <ll-badge tone="primary">{{ index() + 1 }} / {{ rounds().length }}</ll-badge>
            <ll-badge [tone]="score() === rounds().length ? 'success' : 'neutral'">
              ✓ {{ score() }}
            </ll-badge>
          </div>
          @if (finished()) {
            <ll-button size="sm" variant="secondary" (clicked)="restart()">
              <ll-icon name="rotate-ccw" [size]="12" />
              {{ 'lesson.playAgain' | t }}
            </ll-button>
          }
        </div>

        @if (!finished() && round) {
          <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 flex flex-col items-center gap-3 text-center">
            <p class="text-xs font-semibold text-[var(--color-text-secondary)]">
              {{ 'builder.gameListeningPrompt' | t }}
            </p>
            <button
              type="button"
              (click)="speakRequested.emit(round.target)"
              [attr.aria-pressed]="speakingText() === round.target"
              class="inline-flex items-center gap-2.5 rounded-2xl bg-[var(--color-primary)] px-5 py-3 text-sm font-extrabold text-white shadow-sm hover:opacity-95 active:scale-[0.98] transition-all cursor-pointer"
            >
              <ll-icon [name]="speakingText() === round.target ? 'square' : 'volume'" [size]="18" />
              <span>{{ (speakingText() === round.target ? 'lesson.stopAudio' : 'lesson.listen') | t }}</span>
            </button>
            @if (picked() !== null) {
              <p class="text-sm font-extrabold text-[var(--color-primary)]" [attr.lang]="targetLanguage()">
                {{ round.target }}
              </p>
            }
          </div>

          <div class="grid gap-2 sm:grid-cols-2">
            @for (opt of round.options; track $index) {
              @let isPicked = picked() === opt;
              @let isRight = opt === round.correct;
              <button
                type="button"
                (click)="choose(opt)"
                [disabled]="picked() !== null"
                class="rounded-xl border px-3.5 py-2.5 text-left text-xs sm:text-sm font-semibold transition-all cursor-pointer disabled:cursor-default"
                [class.border-[var(--color-success)]]="picked() !== null && isRight"
                [class.bg-[var(--color-success-soft)]]="picked() !== null && isRight"
                [class.text-[var(--color-success)]]="picked() !== null && isRight"
                [class.border-[var(--color-danger)]]="isPicked && !isRight"
                [class.bg-[var(--color-danger-soft)]]="isPicked && !isRight"
                [class.text-[var(--color-danger)]]="isPicked && !isRight"
                [class.border-[var(--color-border)]]="picked() === null || (!isRight && !isPicked)"
                [class.bg-[var(--color-surface-card)]]="picked() === null || (!isRight && !isPicked)"
                [class.text-[var(--color-text-primary)]]="picked() === null || (!isRight && !isPicked)"
                [class.hover:border-[var(--color-primary)]]="picked() === null"
              >
                {{ opt }}
              </button>
            }
          </div>

          @if (picked() !== null) {
            <div class="flex items-center justify-end">
              <ll-button size="sm" variant="primary" (clicked)="next()">
                {{ index() + 1 < rounds().length ? ('common.next' | t) : ('builder.gameFinishBtn' | t) }} →
              </ll-button>
            </div>
          }
        } @else {
          <div class="rounded-2xl border border-[var(--color-success)]/40 bg-[var(--color-success-soft)]/50 p-4 text-center space-y-2">
            <p class="text-sm font-extrabold text-[var(--color-success)]">
              🎉 {{ 'builder.gameCompletedScore' | t: { score: score(), total: rounds().length } }}
            </p>
            <ll-button size="sm" variant="secondary" (clicked)="restart()">
              <ll-icon name="rotate-ccw" [size]="12" />
              {{ 'lesson.playAgain' | t }}
            </ll-button>
          </div>
        }
      </div>
    }
  `,
})
export class UiListeningQuiz {
  readonly cards = input.required<readonly HandbookExample[]>();
  readonly targetLanguage = input<string>('es');
  readonly speakingText = input<string | null>(null);
  readonly speakRequested = output<string>();

  protected readonly rounds = computed(() => buildRounds(this.cards()));
  protected readonly index = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly score = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly picked = signal<string | null>(null);
  protected readonly finished = linkedSignal({ source: this.cards, computation: () => false });

  protected readonly currentRound = computed(() => this.rounds()[this.index()] ?? null);

  protected choose(option: string): void {
    const round = this.currentRound();
    if (!round || this.picked() !== null) return;
    this.picked.set(option);
    if (option === round.correct) {
      this.score.update((s) => s + 1);
    }
  }

  protected next(): void {
    this.picked.set(null);
    if (this.index() + 1 >= this.rounds().length) {
      this.finished.set(true);
    } else {
      this.index.update((i) => i + 1);
    }
  }

  protected restart(): void {
    this.index.set(0);
    this.score.set(0);
    this.picked.set(null);
    this.finished.set(false);
  }
}
