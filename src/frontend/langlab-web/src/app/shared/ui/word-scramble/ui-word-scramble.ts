import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiIcon } from '../icon/ui-icon';
import type { HandbookExample } from '../lesson-handbook/handbook.models';

interface ScrambleRound {
  readonly word: string;
  readonly translation: string;
  readonly tiles: readonly { readonly id: number; readonly char: string }[];
}

function scrambleChars(word: string, seed: number): readonly { readonly id: number; readonly char: string }[] {
  const chars = Array.from(word);
  const indexed = chars.map((char, id) => ({ id, char }));
  const sorted = [...indexed].sort((a, b) => {
    const ha = (a.char.charCodeAt(0) * 17 + a.id * 31 + seed * 13) % 97;
    const hb = (b.char.charCodeAt(0) * 17 + b.id * 31 + seed * 13) % 97;
    return ha - hb;
  });
  // Avoid exact original order
  if (sorted.map((s) => s.char).join('') === word && sorted.length > 1) {
    const [first, ...rest] = sorted;
    return [...rest, first];
  }
  return sorted;
}

function buildScrambleRounds(cards: readonly HandbookExample[]): readonly ScrambleRound[] {
  const seen = new Set<string>();
  const rounds: ScrambleRound[] = [];
  for (const card of cards) {
    const clean = card.target
      .trim()
      .replace(/^[¡¿"'«»]+|[.,!?;:"'«»]+$/g, '')
      .trim();
    if (!clean || clean.includes(' ') || clean.length < 3 || clean.length > 12) continue;
    const key = clean.toLowerCase();
    if (seen.has(key)) continue;
    seen.add(key);
    rounds.push({
      word: clean,
      translation: card.translation,
      tiles: scrambleChars(clean, rounds.length + 1),
    });
    if (rounds.length >= 6) break;
  }
  return rounds;
}

@Component({
  selector: 'll-word-scramble',
  imports: [TranslatePipe, UiBadge, UiButton, UiIcon],
  template: `
    @if (rounds().length > 0) {
      @let round = currentRound();
      <div class="space-y-3.5">
        <div class="flex flex-wrap items-center justify-between gap-2 text-xs">
          <div class="flex items-center gap-2">
            <ll-badge tone="primary">{{ index() + 1 }} / {{ rounds().length }}</ll-badge>
            <ll-badge [tone]="solvedCount() === rounds().length ? 'success' : 'neutral'">
              ✓ {{ solvedCount() }}
            </ll-badge>
          </div>
          @if (round && !finished()) {
            <div class="flex items-center gap-1.5">
              <ll-button size="sm" variant="ghost" (clicked)="speakRequested.emit(round.word)">
                <ll-icon name="volume" [size]="12" />
                {{ 'lesson.listen' | t }}
              </ll-button>
              <ll-button size="sm" variant="ghost" (clicked)="useHint()" [disabled]="status() === 'correct'">
                <ll-icon name="lightbulb" [size]="12" />
                {{ 'builder.gameHintBtn' | t }}
              </ll-button>
            </div>
          }
        </div>

        @if (!finished() && round) {
          <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 space-y-3">
            <p class="text-xs font-semibold text-[var(--color-text-secondary)] text-center">
              {{ 'builder.gameScramblePrompt' | t }}:
              <strong class="text-[var(--color-text-primary)]">{{ round.translation }}</strong>
            </p>

            <!-- Answer Slots -->
            <div
              class="min-h-[48px] flex flex-wrap items-center justify-center gap-1.5 rounded-xl border-2 border-dashed p-2.5 transition-colors"
              [class.border-[var(--color-success)]]="status() === 'correct'"
              [class.bg-[var(--color-success-soft)]/40]="status() === 'correct'"
              [class.border-[var(--color-danger)]]="status() === 'wrong'"
              [class.bg-[var(--color-danger-soft)]/35]="status() === 'wrong'"
              [class.border-[var(--color-border)]]="status() === 'idle'"
            >
              @for (tileId of pickedIds(); track tileId; let pIdx = $index) {
                <button
                  type="button"
                  (click)="removeAt(pIdx)"
                  [disabled]="status() === 'correct'"
                  [attr.lang]="targetLanguage()"
                  class="inline-flex h-9 min-w-[34px] px-2 items-center justify-center rounded-xl border border-[var(--color-primary)] bg-[var(--color-primary-soft)] text-sm font-extrabold text-[var(--color-primary-on-soft)] cursor-pointer hover:opacity-85 disabled:cursor-default"
                >
                  {{ tileChar(tileId) }}
                </button>
              } @empty {
                <span class="text-xs text-[var(--color-text-muted)]">
                  {{ 'builder.gameScrambleDropHint' | t }}
                </span>
              }
            </div>

            <!-- Letter Pool -->
            <div class="flex flex-wrap items-center justify-center gap-1.5">
              @for (tile of round.tiles; track tile.id) {
                @let used = pickedIds().includes(tile.id);
                <button
                  type="button"
                  (click)="pickTile(tile.id)"
                  [disabled]="used || status() === 'correct'"
                  [attr.lang]="targetLanguage()"
                  class="inline-flex h-9 min-w-[34px] px-2 items-center justify-center rounded-xl border text-sm font-extrabold transition-all cursor-pointer disabled:opacity-25 disabled:cursor-default"
                  [class]="
                    used
                      ? 'border-[var(--color-border)] bg-[var(--color-surface-canvas)] text-[var(--color-text-muted)]'
                      : 'border-[var(--color-border)] bg-[var(--color-surface-canvas)] text-[var(--color-text-primary)] hover:border-[var(--color-primary)] hover:bg-[var(--color-primary-soft)]/50'
                  "
                >
                  {{ tile.char }}
                </button>
              }
            </div>

            <div class="flex flex-wrap items-center justify-between gap-2 pt-1">
              <ll-button size="sm" variant="ghost" (clicked)="clearPicked()" [disabled]="pickedIds().length === 0 || status() === 'correct'">
                {{ 'builder.gameClearBtn' | t }}
              </ll-button>
              @if (status() === 'correct') {
                <ll-button size="sm" variant="primary" (clicked)="next()">
                  {{ index() + 1 < rounds().length ? ('common.next' | t) : ('builder.gameFinishBtn' | t) }} →
                </ll-button>
              } @else {
                <ll-button size="sm" variant="primary" (clicked)="check()" [disabled]="pickedIds().length !== round.tiles.length">
                  {{ 'lesson.checkAnswer' | t }}
                </ll-button>
              }
            </div>
          </div>
        } @else {
          <div class="rounded-2xl border border-[var(--color-success)]/40 bg-[var(--color-success-soft)]/50 p-4 text-center space-y-2">
            <p class="text-sm font-extrabold text-[var(--color-success)]">
              🎉 {{ 'builder.gameCompletedScore' | t: { score: solvedCount(), total: rounds().length } }}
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
export class UiWordScramble {
  readonly cards = input.required<readonly HandbookExample[]>();
  readonly targetLanguage = input<string>('es');
  readonly speakRequested = output<string>();

  protected readonly rounds = computed(() => buildScrambleRounds(this.cards()));
  protected readonly index = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly solvedCount = linkedSignal({ source: this.cards, computation: () => 0 });
  protected readonly pickedIds = signal<readonly number[]>([]);
  protected readonly status = signal<'idle' | 'correct' | 'wrong'>('idle');
  protected readonly finished = linkedSignal({ source: this.cards, computation: () => false });

  protected readonly currentRound = computed(() => this.rounds()[this.index()] ?? null);

  protected tileChar(id: number): string {
    return this.currentRound()?.tiles.find((t) => t.id === id)?.char ?? '';
  }

  protected pickTile(id: number): void {
    if (this.status() === 'correct' || this.pickedIds().includes(id)) return;
    this.status.set('idle');
    this.pickedIds.update((list) => [...list, id]);
  }

  protected removeAt(idx: number): void {
    if (this.status() === 'correct') return;
    this.status.set('idle');
    this.pickedIds.update((list) => list.filter((_, i) => i !== idx));
  }

  protected clearPicked(): void {
    this.pickedIds.set([]);
    this.status.set('idle');
  }

  protected useHint(): void {
    const round = this.currentRound();
    if (!round || this.status() === 'correct') return;
    const expectedChars = Array.from(round.word);
    // Keep valid prefix and append next correct tile
    const validIds: number[] = [];
    for (let i = 0; i < this.pickedIds().length; i++) {
      if (this.tileChar(this.pickedIds()[i]).toLowerCase() === expectedChars[i]?.toLowerCase()) {
        validIds.push(this.pickedIds()[i]);
      } else {
        break;
      }
    }
    const nextChar = expectedChars[validIds.length];
    if (!nextChar) return;
    const nextTile = round.tiles.find(
      (t) => !validIds.includes(t.id) && t.char.toLowerCase() === nextChar.toLowerCase(),
    );
    if (nextTile) {
      this.pickedIds.set([...validIds, nextTile.id]);
      this.status.set('idle');
    }
  }

  protected check(): void {
    const round = this.currentRound();
    if (!round) return;
    const built = this.pickedIds().map((id) => this.tileChar(id)).join('');
    if (built.toLowerCase() === round.word.toLowerCase()) {
      this.status.set('correct');
      this.solvedCount.update((c) => c + 1);
      this.speakRequested.emit(round.word);
    } else {
      this.status.set('wrong');
    }
  }

  protected next(): void {
    this.pickedIds.set([]);
    this.status.set('idle');
    if (this.index() + 1 >= this.rounds().length) {
      this.finished.set(true);
    } else {
      this.index.update((i) => i + 1);
    }
  }

  protected restart(): void {
    this.index.set(0);
    this.solvedCount.set(0);
    this.pickedIds.set([]);
    this.status.set('idle');
    this.finished.set(false);
  }
}
