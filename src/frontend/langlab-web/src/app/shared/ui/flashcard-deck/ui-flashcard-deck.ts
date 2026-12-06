import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { TargetText } from '../target-text/target-text';

export interface FlashcardItem {
  readonly target: string;
  readonly translation: string;
  readonly phonetics?: string | null;
  readonly ipa?: string | null;
}

@Component({
  selector: 'll-flashcard-deck',
  imports: [TargetText, TranslatePipe, UiBadge, UiButton],
  templateUrl: './ui-flashcard-deck.html',
})
export class UiFlashcardDeck {
  readonly cards = input.required<readonly FlashcardItem[]>();
  readonly targetLanguage = input<string>('es');
  readonly showPhonetics = input(true);
  readonly studiedWords = input<readonly string[]>([]);
  readonly speakingText = input<string | null>(null);

  readonly wordStudied = output<string>();
  readonly speakRequested = output<string>();

  protected readonly currentIndex = linkedSignal<readonly FlashcardItem[], number>({
    source: this.cards,
    computation: () => 0,
  });

  protected readonly flipped = signal(false);

  protected readonly currentCard = computed<FlashcardItem | null>(() => {
    const list = this.cards();
    if (list.length === 0) return null;
    return list[this.currentIndex() % list.length] ?? null;
  });

  protected readonly studiedCount = computed(() => {
    const set = new Set(this.studiedWords());
    return this.cards().filter((c) => set.has(c.target)).length;
  });

  protected readonly isCurrentStudied = computed(() => {
    const card = this.currentCard();
    return card ? this.studiedWords().includes(card.target) : false;
  });

  protected readonly isCurrentSpeaking = computed(() => {
    const card = this.currentCard();
    const active = this.speakingText();
    return Boolean(card && active && card.target.replace(/\s+/g, ' ').trim() === active);
  });

  protected flip(): void {
    this.flipped.update((v) => !v);
  }

  protected prev(): void {
    const len = this.cards().length;
    if (len === 0) return;
    this.flipped.set(false);
    this.currentIndex.update((i) => (i - 1 + len) % len);
  }

  protected next(): void {
    const len = this.cards().length;
    if (len === 0) return;
    this.flipped.set(false);
    this.currentIndex.update((i) => (i + 1) % len);
  }

  protected markKnown(): void {
    const card = this.currentCard();
    if (!card) return;
    if (!this.isCurrentStudied()) {
      this.wordStudied.emit(card.target);
    }
    this.next();
  }

  protected onSpeak(event: Event): void {
    event.stopPropagation();
    const card = this.currentCard();
    if (card) {
      this.speakRequested.emit(card.target);
    }
  }
}
