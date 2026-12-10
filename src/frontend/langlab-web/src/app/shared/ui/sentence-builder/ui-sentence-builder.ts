import { Component, computed, input, linkedSignal, output } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { normalizeAnswer, type SentenceAnswer, type SentenceAttempt, type TrainerChange } from '../lesson-handbook/handbook.models';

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
  readonly savedAttempt = input<SentenceAttempt>();
  readonly attemptChange = output<TrainerChange<SentenceAttempt>>();
  readonly previouslyCompleted = input(false);
  readonly targetLanguage = input<string>('es');

  readonly completed = output<void>();
  readonly speakRequested = output<string>();

  private readonly attempt = linkedSignal<SentenceAttempt>(() => {
    const items = this.items();
    const saved = this.savedAttempt();
    if (saved) return saved;
    const answers: Record<number, SentenceAnswer> = {};
    if (this.previouslyCompleted()) {
      items.forEach((item, index) => {
        answers[index] = {
          pickedIds: item.sentence.trim().split(/\s+/).map((_, id) => id),
          feedback: 'correct',
          solved: true,
        };
      });
    }
    return { index: 0, answers };
  });
  protected readonly currentIndex = computed(() => this.items()[this.attempt().index] ? this.attempt().index : 0);
  protected readonly solvedIndexes = computed(() => new Set(
    this.items().map((_, i) => i).filter(i => this.attempt().answers[i]?.solved),
  ));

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

  private readonly answer = computed(() => this.attempt().answers[this.currentIndex()]);
  protected readonly pickedIds = computed(() => this.answer()?.pickedIds ?? []);
  protected readonly feedback = computed(() => this.answer()?.feedback ?? 'idle');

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
    this.setAnswer([...this.pickedIds(), id], 'idle');
  }

  protected removeChip(id: number): void {
    this.setAnswer(this.pickedIds().filter(chip => chip !== id), 'idle');
  }

  protected clearPicked(): void {
    this.attempt.set({ index: 0, answers: {} });
    this.attemptChange.emit({ attempt: this.attempt(), completed: false, reset: true });
  }

  protected checkSentence(): void {
    const item = this.currentItem();
    if (!item) return;
    const built = this.pickedChips().map((c) => c.text).join(' ');
    const correct = normalizeAnswer(built) === normalizeAnswer(item.sentence);
    this.setAnswer(this.pickedIds(), correct ? 'correct' : 'wrong');
    if (correct) {
      this.speakRequested.emit(item.sentence);
      if (this.solvedIndexes().size === this.items().length) this.completed.emit();
    }
  }

  private setAnswer(pickedIds: readonly number[], feedback: SentenceAnswer['feedback']): void {
    const index = this.currentIndex();
    const answer = { pickedIds, feedback, solved: feedback === 'correct' || !!this.answer()?.solved };
    this.saveAttempt({ index, answers: { ...this.attempt().answers, [index]: answer } });
  }

  protected selectIndex(index: number): void {
    if (index !== this.currentIndex()) this.saveAttempt({ ...this.attempt(), index });
  }

  private saveAttempt(attempt: SentenceAttempt): void {
    this.attempt.set(attempt);
    this.attemptChange.emit({ attempt, completed: this.solvedIndexes().size === this.items().length });
  }

  protected readonly canClear = computed(() => Object.values(this.attempt().answers)
    .some(answer => answer.solved || answer.pickedIds.length > 0));
}
