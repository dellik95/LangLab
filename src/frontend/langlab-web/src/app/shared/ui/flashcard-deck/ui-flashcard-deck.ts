import { DOCUMENT } from '@angular/common';
import { Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { TargetText } from '../target-text/target-text';

const DRAG_THRESHOLD_PX = 5;
const SWIPE_THRESHOLD_PX = 36;

export interface FlashcardItem {
  readonly target: string;
  readonly translation: string;
  readonly phonetics?: string | null;
  readonly ipa?: string | null;
}

@Component({
  styleUrl: './flip.css',
  selector: 'll-flashcard-deck',
  imports: [TargetText, TranslatePipe, UiBadge, UiButton],
  templateUrl: './ui-flashcard-deck.html',
})
export class UiFlashcardDeck {
  private readonly document = inject(DOCUMENT);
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

  protected readonly entryAnimation = signal('');
  protected readonly flipped = signal(false);
  private pointerDownPos: { x: number; y: number; id: number; started: number } | null = null;
  private handledTouch = false;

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

  protected onCardPointerDown(event: PointerEvent): void {
    if (event.button !== 0 || !event.isPrimary) return;
    this.handledTouch = false;
    this.pointerDownPos = (event.target as Element).closest('button, a, input, textarea, [data-no-flip]')
      ? null : { x: event.clientX, y: event.clientY, id: event.pointerId, started: event.timeStamp };
  }

  protected onCardPointerUp(event: PointerEvent): void {
    const start = this.pointerDownPos;
    if (!start || event.pointerId !== start.id || event.pointerType !== 'touch') return;
    const dx = event.clientX - start.x;
    const dy = event.clientY - start.y;
    this.handledTouch = true;
    this.pointerDownPos = null;
    if (Math.abs(dx) >= SWIPE_THRESHOLD_PX && Math.abs(dx) > Math.abs(dy)) {
      if (dx < 0) this.next();
      else this.prev();
    } else if (Math.hypot(dx, dy) <= DRAG_THRESHOLD_PX && event.timeStamp - start.started < 500
      && !this.document.defaultView?.getSelection()?.toString().trim()) {
      this.flip();
    }
  }

  protected cancelCardGesture(): void {
    this.pointerDownPos = null;
    this.handledTouch = false;
  }

  protected onCardClick(event: MouseEvent): void {
    if (this.handledTouch && event.detail !== 0) {
      this.handledTouch = false;
      return;
    }
    const target = event.target as HTMLElement | null;
    if (target?.closest('button, a, input, textarea, [data-no-flip], [role="menuitem"], [role="dialog"]')) {
      this.pointerDownPos = null;
      return;
    }

    if (this.pointerDownPos) {
      const dx = Math.abs(event.clientX - this.pointerDownPos.x);
      const dy = Math.abs(event.clientY - this.pointerDownPos.y);
      this.pointerDownPos = null;
      if (dx > DRAG_THRESHOLD_PX || dy > DRAG_THRESHOLD_PX) {
        return;
      }
    }

    const selectedText = this.document.defaultView?.getSelection()?.toString().trim() ?? '';
    if (selectedText.length > 0) {
      return;
    }

    this.flip();
  }

  protected prev(): void {
    this.move(-1);
  }

  protected next(): void {
    this.move(1);
  }

  private move(step: -1 | 1): void {
    const length = this.cards().length;
    this.flipped.set(false);
    if (length < 2) return;
    this.entryAnimation.set(step === 1 ? 'll-card-from-right' : 'll-card-from-left');
    this.currentIndex.update(index => (index + step + length) % length);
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
