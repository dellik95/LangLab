import { DOCUMENT } from '@angular/common';
import { afterRenderEffect, Directive, ElementRef, inject, input, output } from '@angular/core';

// Transient word actions allow Tab to leave, unlike the modal focus trap.
@Directive({
  selector: '[llWordSurface]',
  host: {
    '(keydown)': 'onKey($event)',
    '(document:pointerdown)': 'outside($event)',
    '(focusout)': 'onBlur($event)',
  },
})
export class WordSurface {
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly origin = inject(DOCUMENT).activeElement;
  readonly editing = input(false);
  readonly dismissed = output<void>();

  constructor() {
    afterRenderEffect(() => {
      const initial = this.editing() ? 'input' : '[role="menuitem"]:not([disabled]):not([aria-disabled="true"]), button:not([disabled])';
      this.element.querySelector<HTMLElement>(initial)?.focus({ preventScroll: true });
    });
  }

  protected onKey(event: KeyboardEvent): void {
    if (event.isComposing) return;
    if (event.key === 'Escape' || (event.key === 'Tab' && !this.editing())) {
      // Resume native Tab navigation from the trigger, not the floating menu at the end of the page.
      if (event.key === 'Escape') event.preventDefault();
      event.stopPropagation();
      this.dismissed.emit();
      if (this.origin instanceof HTMLElement && this.origin.isConnected) this.origin.focus({ preventScroll: true });
      return;
    }
    if (this.editing() || !['Home', 'End', 'ArrowDown', 'ArrowUp'].includes(event.key)) return;
    const items = Array.from(this.element.querySelectorAll<HTMLElement>(
      'button:not([disabled]), a[href], [role="menuitem"][tabindex]:not([aria-disabled="true"])',
    ));
    const current = items.indexOf(event.target as HTMLElement);
    if (current < 0) return;
    event.preventDefault();
    const next = event.key === 'Home' ? 0 : event.key === 'End' ? items.length - 1
      : (current + (event.key === 'ArrowUp' ? -1 : 1) + items.length) % items.length;
    items[next].focus();
  }

  protected outside(event: PointerEvent): void {
    if (!this.element.contains(event.target as Node)) this.dismissed.emit();
  }

  protected onBlur(event: FocusEvent): void {
    if (event.relatedTarget instanceof Node && !this.element.contains(event.relatedTarget)) this.dismissed.emit();
  }
}
