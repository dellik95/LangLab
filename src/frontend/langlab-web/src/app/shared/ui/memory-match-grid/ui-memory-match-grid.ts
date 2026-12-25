import { Component, DestroyRef, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiIcon } from '../icon/ui-icon';
import type { FlashcardItem } from '../flashcard-deck/ui-flashcard-deck';

interface MatchTile {
  readonly tileId: string;
  readonly pairId: number;
  readonly side: 'target' | 'translation';
  readonly text: string;
  readonly targetText: string;
}

const MAX_GRID_PAIRS = 6;
const PENALTY_TENTHS = 15; // +1.5s penalty per mismatch (Quizlet Match style)
const BEST_KEY_PREFIX = 'langlab.matchGridBest.v1.';

function buildTiles(cards: readonly FlashcardItem[], seed: number): readonly MatchTile[] {
  const seen = new Set<string>();
  const pairs: { pairId: number; target: string; translation: string }[] = [];
  for (const card of cards) {
    const target = card.target.trim();
    const translation = card.translation.trim();
    if (!target || !translation || target.length > 48 || translation.length > 64) continue;
    const key = target.toLowerCase();
    if (seen.has(key)) continue;
    seen.add(key);
    pairs.push({ pairId: pairs.length + 1, target, translation });
    if (pairs.length >= MAX_GRID_PAIRS) break;
  }

  const raw: MatchTile[] = [];
  for (const p of pairs) {
    raw.push({ tileId: `t-${p.pairId}`, pairId: p.pairId, side: 'target', text: p.target, targetText: p.target });
    raw.push({ tileId: `m-${p.pairId}`, pairId: p.pairId, side: 'translation', text: p.translation, targetText: p.target });
  }

  return raw.sort((a, b) => {
    const ha = (a.pairId * 37 + (a.side === 'target' ? 11 : 23) + a.text.length * 13 + seed * 19) % 101;
    const hb = (b.pairId * 37 + (b.side === 'target' ? 11 : 23) + b.text.length * 13 + seed * 19) % 101;
    return ha - hb;
  });
}

function readBestTenths(key: string): number | null {
  try {
    const val = globalThis.localStorage?.getItem(BEST_KEY_PREFIX + key);
    if (!val) return null;
    const parsed = Number(val);
    return Number.isFinite(parsed) && parsed > 0 ? parsed : null;
  } catch {
    return null;
  }
}

function saveBestTenths(key: string, tenths: number): void {
  try {
    globalThis.localStorage?.setItem(BEST_KEY_PREFIX + key, String(tenths));
  } catch {
    /* Optional local best score. */
  }
}

@Component({
  selector: 'll-memory-match-grid',
  imports: [TranslatePipe, UiBadge, UiButton, UiIcon],
  template: `
    @if (pairCount() >= 3) {
      <div class="space-y-4">
        <!-- Stats & timer bar -->
        <div class="flex flex-wrap items-center justify-between gap-2 text-xs">
          <div class="flex flex-wrap items-center gap-2">
            <ll-badge tone="primary">
              <ll-icon name="clock" [size]="12" />
              {{ formattedTime() }}s
            </ll-badge>
            <ll-badge [tone]="matchedPairs().size === pairCount() ? 'success' : 'neutral'">
              {{ matchedPairs().size }} / {{ pairCount() }}
            </ll-badge>
            @if (combo() >= 2 && !completed()) {
              <ll-badge tone="warm">🔥 ×{{ combo() }}</ll-badge>
            }
            @if (penaltyFlash()) {
              <ll-badge tone="danger">+1.5s</ll-badge>
            }
            @if (bestTenths(); as best) {
              <ll-badge tone="neutral">
                🏆 {{ (best / 10).toFixed(1) }}s
              </ll-badge>
            }
          </div>
          <ll-button size="sm" variant="ghost" (clicked)="restart()">
            <ll-icon name="rotate-ccw" [size]="12" />
            {{ 'lesson.playAgain' | t }}
          </ll-button>
        </div>

        @if (!completed()) {
          <p class="text-xs text-[var(--color-text-secondary)]">
            {{ 'lesson.matchGridInstructions' | t }}
          </p>

          <div class="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 gap-2.5">
            @for (tile of tiles(); track tile.tileId) {
              @let isMatched = matchedPairs().has(tile.pairId);
              @let isSelected = selectedTileId() === tile.tileId;
              @let isWrong = wrongTileIds().includes(tile.tileId);
              <button
                type="button"
                (click)="pickTile(tile)"
                [disabled]="isMatched"
                [attr.aria-pressed]="isSelected"
                [attr.lang]="tile.side === 'target' ? targetLanguage() : null"
                class="min-h-[78px] rounded-2xl border p-3 text-center text-xs sm:text-sm font-bold leading-snug transition-all duration-200 flex flex-col items-center justify-center gap-1"
                [class.opacity-20]="isMatched"
                [class.scale-95]="isMatched"
                [class.border-[var(--color-success)]]="isMatched"
                [class.bg-[var(--color-success-soft)]/50]="isMatched"
                [class.border-[var(--color-danger)]]="isWrong"
                [class.bg-[var(--color-danger-soft)]/60]="isWrong"
                [class.text-[var(--color-danger)]]="isWrong"
                [class.border-[var(--color-primary)]]="isSelected && !isWrong && !isMatched"
                [class.bg-[var(--color-primary-soft)]]="isSelected && !isWrong && !isMatched"
                [class.text-[var(--color-primary-on-soft)]]="isSelected && !isWrong && !isMatched"
                [class.ring-2]="isSelected && !isWrong && !isMatched"
                [class.ring-[var(--color-primary)]/40]="isSelected && !isWrong && !isMatched"
                [class.border-[var(--color-border)]]="!isSelected && !isWrong && !isMatched"
                [class.bg-[var(--color-surface-canvas)]]="!isSelected && !isWrong && !isMatched"
                [class.text-[var(--color-text-primary)]]="!isSelected && !isWrong && !isMatched"
                [class.hover:border-[var(--color-primary)]]="!isMatched"
                [class.cursor-pointer]="!isMatched"
                [class.cursor-default]="isMatched"
              >
                <span>{{ tile.text }}</span>
                @if (isMatched) {
                  <span class="text-[11px] font-extrabold text-[var(--color-success)]">✓</span>
                }
              </button>
            }
          </div>
        } @else {
          <div
            aria-live="polite"
            class="rounded-2xl border border-[var(--color-success)]/45 bg-[var(--color-success-soft)]/45 p-5 text-center space-y-2.5"
          >
            <p class="text-base sm:text-lg font-extrabold text-[var(--color-success)]">
              ⚡ {{ 'lesson.matchGridCompleted' | t: { time: formattedTime() } }}
            </p>
            @if (isNewRecord()) {
              <p class="text-xs sm:text-sm font-extrabold text-[var(--color-primary)]">
                🏆 {{ 'lesson.matchGridNewBest' | t }}
              </p>
            }
            <p class="text-xs text-[var(--color-text-secondary)]">
              {{ 'lesson.matchGridStats' | t: { pairs: pairCount(), mistakes: mistakes() } }}
            </p>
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
export class UiMemoryMatchGrid {
  private readonly destroyRef = inject(DestroyRef);

  readonly cards = input.required<readonly FlashcardItem[]>();
  readonly deckKey = input<string>('default');
  readonly targetLanguage = input<string>('es');

  readonly wordStudied = output<string>();
  readonly speakRequested = output<string>();

  private readonly seed = signal(1);
  protected readonly tiles = computed(() => buildTiles(this.cards(), this.seed()));
  protected readonly pairCount = computed(() => Math.floor(this.tiles().length / 2));

  protected readonly selectedTileId = linkedSignal<readonly FlashcardItem[], string | null>({
    source: this.cards,
    computation: () => null,
  });
  protected readonly matchedPairs = linkedSignal<readonly FlashcardItem[], ReadonlySet<number>>({
    source: this.cards,
    computation: () => new Set<number>(),
  });
  protected readonly wrongTileIds = signal<readonly string[]>([]);
  protected readonly elapsedTenths = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly combo = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly mistakes = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly penaltyFlash = signal(false);
  protected readonly isNewRecord = signal(false);
  protected readonly bestTenths = linkedSignal<string, number | null>({
    source: this.deckKey,
    computation: (key) => readBestTenths(key),
  });

  private timerId: ReturnType<typeof setInterval> | null = null;
  private clearWrongId: ReturnType<typeof setTimeout> | null = null;
  private penaltyTimerId: ReturnType<typeof setTimeout> | null = null;

  protected readonly completed = computed(
    () => this.pairCount() >= 3 && this.matchedPairs().size === this.pairCount(),
  );

  protected readonly formattedTime = computed(() => (this.elapsedTenths() / 10).toFixed(1));

  constructor() {
    this.destroyRef.onDestroy(() => this.clearTimers());
  }

  private ensureTimerStarted(): void {
    if (this.timerId !== null) return;
    this.timerId = setInterval(() => {
      this.elapsedTenths.update((t) => t + 1);
    }, 100);
  }

  private clearTimers(): void {
    if (this.timerId !== null) {
      clearInterval(this.timerId);
      this.timerId = null;
    }
    if (this.clearWrongId !== null) {
      clearTimeout(this.clearWrongId);
      this.clearWrongId = null;
    }
    if (this.penaltyTimerId !== null) {
      clearTimeout(this.penaltyTimerId);
      this.penaltyTimerId = null;
    }
  }

  protected pickTile(tile: MatchTile): void {
    if (this.matchedPairs().has(tile.pairId) || this.completed()) return;
    this.ensureTimerStarted();

    const firstId = this.selectedTileId();
    if (!firstId) {
      this.wrongTileIds.set([]);
      this.selectedTileId.set(tile.tileId);
      return;
    }

    if (firstId === tile.tileId) {
      this.selectedTileId.set(null);
      return;
    }

    const first = this.tiles().find((t) => t.tileId === firstId);
    if (!first) {
      this.selectedTileId.set(tile.tileId);
      return;
    }

    if (first.pairId === tile.pairId && first.side !== tile.side) {
      // Match!
      this.selectedTileId.set(null);
      this.wrongTileIds.set([]);
      const nextMatched = new Set(this.matchedPairs());
      nextMatched.add(tile.pairId);
      this.matchedPairs.set(nextMatched);
      this.combo.update((c) => c + 1);
      this.wordStudied.emit(tile.targetText);
      this.speakRequested.emit(tile.targetText);

      if (nextMatched.size === this.pairCount()) {
        this.clearTimers();
        const finalTenths = Math.max(1, this.elapsedTenths());
        const prevBest = this.bestTenths();
        if (prevBest === null || finalTenths < prevBest) {
          saveBestTenths(this.deckKey(), finalTenths);
          this.bestTenths.set(finalTenths);
          this.isNewRecord.set(true);
        }
      }
    } else {
      // Mismatch! +1.5s penalty
      this.selectedTileId.set(null);
      this.combo.set(0);
      this.mistakes.update((m) => m + 1);
      this.elapsedTenths.update((t) => t + PENALTY_TENTHS);
      this.wrongTileIds.set([first.tileId, tile.tileId]);
      this.penaltyFlash.set(true);
      if (this.clearWrongId !== null) clearTimeout(this.clearWrongId);
      this.clearWrongId = setTimeout(() => {
        this.wrongTileIds.set([]);
        this.clearWrongId = null;
      }, 500);
      if (this.penaltyTimerId !== null) clearTimeout(this.penaltyTimerId);
      this.penaltyTimerId = setTimeout(() => {
        this.penaltyFlash.set(false);
        this.penaltyTimerId = null;
      }, 900);
    }
  }

  protected restart(): void {
    this.clearTimers();
    this.seed.update((s) => s + 1);
    this.selectedTileId.set(null);
    this.matchedPairs.set(new Set());
    this.wrongTileIds.set([]);
    this.elapsedTenths.set(0);
    this.combo.set(0);
    this.mistakes.set(0);
    this.penaltyFlash.set(false);
    this.isNewRecord.set(false);
  }
}
