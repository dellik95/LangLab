import { DOCUMENT } from '@angular/common';
import { inject } from '@angular/core';
import type { SrsRatingValue } from '../../core/vocabulary/vocabulary.models';

const DRAG_THRESHOLD_PX = 5;
const interactive = 'button, a, input, textarea, select, [contenteditable], [role="dialog"], [role="menuitem"], [data-no-flip]';
const ratings: Record<string, SrsRatingValue> = { '1': 'Again', '2': 'Hard', '3': 'Good', '4': 'Easy' };

export function reviewShortcut(event: KeyboardEvent) {
  if (event.defaultPrevented || event.isComposing || event.repeat || event.ctrlKey || event.metaKey ||
      event.altKey || event.shiftKey || (event.target instanceof HTMLElement && event.target.closest(interactive))) return null;
  if (event.code === 'Space') return 'flip';
  if (event.key.toLowerCase() === 'r') return 'speak';
  return ratings[event.key] ?? null;
}

export class CardGesture {
  private readonly document = inject(DOCUMENT);
  private pointerDownPos: { x: number; y: number } | null = null;
  constructor(private readonly flipCard: () => void) {}

  onCardPointerDown(event: PointerEvent): void {
    if (event.button !== 0) return;
    this.pointerDownPos = { x: event.clientX, y: event.clientY };
  }

  onCardClick(event: MouseEvent): void {
    const target = event.target as HTMLElement | null;
    if (
      target?.closest(
        'button, a, input, textarea, select, ll-speak-button, [data-no-flip], [role="menuitem"], [role="dialog"]',
      )
    ) {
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

    this.flipCard();
  }

  onCardEnter(event: Event): void {
    if (event instanceof KeyboardEvent && (event.repeat || event.isComposing)) return;
    const target = event.target as HTMLElement | null;
    if (target?.closest(interactive)) {
      return;
    }
    event.preventDefault();
    this.flipCard();
  }

}
