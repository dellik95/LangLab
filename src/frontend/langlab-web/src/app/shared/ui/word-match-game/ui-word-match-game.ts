import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { TargetText } from '../target-text/target-text';

export interface WordPairItem {
  readonly id: number;
  readonly target: string;
  readonly translation: string;
}

@Component({
  selector: 'll-word-match-game',
  imports: [TargetText, TranslatePipe, UiBadge, UiButton],
  templateUrl: './ui-word-match-game.html',
})
export class UiWordMatchGame {
  readonly pairs = input.required<readonly WordPairItem[]>();
  readonly targetLanguage = input<string>('es');

  readonly completed = output<void>();
  readonly speakRequested = output<string>();

  protected readonly roundSeed = signal(1);
  protected readonly selectedLeftId = signal<number | null>(null);
  protected readonly matchedIds = linkedSignal<readonly WordPairItem[], ReadonlySet<number>>({
    source: this.pairs,
    computation: () => new Set<number>(),
  });
  protected readonly wrongPair = signal<{ left: number; right: number } | null>(null);

  protected readonly rightItems = computed<readonly WordPairItem[]>(() => {
    const seed = this.roundSeed();
    const list = [...this.pairs()];
    // Deterministic Fisher-Yates shuffle based on seed + length so order differs from left column
    for (let i = list.length - 1; i > 0; i--) {
      const j = (i * 7 + seed * 13 + list[i].target.length) % (i + 1);
      [list[i], list[j]] = [list[j], list[i]];
    }
    if (list.length > 1 && list.every((item, idx) => item.id === this.pairs()[idx]?.id)) {
      const first = list.shift()!;
      list.push(first);
    }
    return list;
  });

  protected readonly allMatched = computed(
    () => this.pairs().length > 0 && this.matchedIds().size >= this.pairs().length,
  );

  protected selectLeft(item: WordPairItem): void {
    if (this.matchedIds().has(item.id)) return;
    this.wrongPair.set(null);
    this.selectedLeftId.set(item.id);
    this.speakRequested.emit(item.target);
  }

  protected selectRight(item: WordPairItem): void {
    if (this.matchedIds().has(item.id)) return;
    const leftId = this.selectedLeftId();
    if (leftId === null) return;

    if (leftId === item.id) {
      this.wrongPair.set(null);
      this.selectedLeftId.set(null);
      const next = new Set([...this.matchedIds(), item.id]);
      this.matchedIds.set(next);
      if (next.size === this.pairs().length) {
        this.completed.emit();
      }
    } else {
      this.wrongPair.set({ left: leftId, right: item.id });
    }
  }

  protected reset(): void {
    this.matchedIds.set(new Set());
    this.selectedLeftId.set(null);
    this.wrongPair.set(null);
    this.roundSeed.update((s) => s + 1);
  }
}
