import { Component, computed, input, linkedSignal, output } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { normalizeAnswer } from '../lesson-handbook/handbook.models';

export interface SentenceBuilderItem {
  readonly prompt: string;
  readonly sentence: string;
}

interface WordChip {
  readonly id: number;
  readonly text: string;
}

@Component({
  selector: 'll-sentence-builder',
  imports: [TranslatePipe, UiBadge, UiButton],
  templateUrl: './ui-sentence-builder.html',
})
export class UiSentenceBuilder {
  readonly items = input.required<readonly SentenceBuilderItem[]>();
  readonly previouslyCompleted = input(false);
  readonly targetLanguage = input<string>('es');

  readonly completed = output<void>();
  readonly speakRequested = output<string>();

  protected readonly currentIndex = linkedSignal<readonly SentenceBuilderItem[], number>({
    source: this.items,
    computation: () => 0,
  });

  protected readonly solvedIndexes = linkedSignal<readonly SentenceBuilderItem[], ReadonlySet<number>>({
    source: this.items,
    computation: (items) => new Set(this.previouslyCompleted() ? items.map((_, index) => index) : []),
  });

  protected readonly currentItem = computed<SentenceBuilderItem | null>(() => {
    const list = this.items();
    return list[this.currentIndex()] ?? null;
  });

  private readonly sentenceChips = computed<readonly WordChip[]>(() => {
    const item = this.currentItem();
    if (!item) return [];
    const tokens = item.sentence.split(/\s+/).filter((t) => t.length > 0);
    return tokens.map((text, id) => ({ id, text }));
  });

  protected readonly allChips = computed<readonly WordChip[]>(() => {
    // Deterministic shuffle so words are scrambled
    const shuffled = [...this.sentenceChips()];
    for (let i = shuffled.length - 1; i > 0; i--) {
      const j = (i * 5 + this.currentIndex() * 3 + shuffled[i].text.length) % (i + 1);
      [shuffled[i], shuffled[j]] = [shuffled[j], shuffled[i]];
    }
    if (shuffled.length > 1 && shuffled.every((c, idx) => c.id === idx)) {
      const first = shuffled.shift()!;
      shuffled.push(first);
    }
    return shuffled;
  });

  private readonly currentSolved = computed(() => this.solvedIndexes().has(this.currentIndex()));

  protected readonly pickedIds = linkedSignal<readonly number[]>(() => {
    const chips = this.sentenceChips();
    return this.currentSolved() ? chips.map((chip) => chip.id) : [];
  });

  protected readonly feedback = linkedSignal<'idle' | 'correct' | 'wrong'>(() => {
    this.currentItem();
    return this.currentSolved() ? 'correct' : 'idle';
  });

  protected readonly availableChips = computed(() => {
    const used = new Set(this.pickedIds());
    return this.allChips().filter((c) => !used.has(c.id));
  });

  protected readonly pickedChips = computed(() => {
    const map = new Map(this.allChips().map((c) => [c.id, c]));
    return this.pickedIds()
      .map((id) => map.get(id))
      .filter((c): c is WordChip => c !== undefined);
  });

  protected pickChip(id: number): void {
    this.feedback.set('idle');
    this.pickedIds.update((list) => [...list, id]);
  }

  protected removeChip(id: number): void {
    this.feedback.set('idle');
    this.pickedIds.update((list) => list.filter((x) => x !== id));
  }

  protected clearPicked(): void {
    this.feedback.set('idle');
    this.pickedIds.set([]);
  }

  protected checkSentence(): void {
    const item = this.currentItem();
    if (!item) return;
    const built = this.pickedChips().map((c) => c.text).join(' ');
    if (normalizeAnswer(built) === normalizeAnswer(item.sentence)) {
      this.feedback.set('correct');
      this.speakRequested.emit(item.sentence);
      const nextSolved = new Set([...this.solvedIndexes(), this.currentIndex()]);
      this.solvedIndexes.set(nextSolved);
      if (nextSolved.size === this.items().length) {
        this.completed.emit();
      }
    } else {
      this.feedback.set('wrong');
    }
  }

  protected selectIndex(index: number): void {
    this.currentIndex.set(index);
  }
}
