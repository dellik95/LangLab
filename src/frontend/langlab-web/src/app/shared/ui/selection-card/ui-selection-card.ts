import { Component, input, output } from '@angular/core';

@Component({
  selector: 'll-selection-card',
  host: {
    class: 'block h-full',
  },
  template: `
    <button
      type="button"
      [attr.aria-pressed]="selected()"
      (click)="toggled.emit()"
      class="w-full h-full text-left rounded-2xl border-2 p-4 transition-all cursor-pointer flex items-center justify-between gap-3"
      [class.border-[var(--color-primary)]]="selected()"
      [class.bg-[var(--color-primary-soft)]]="selected()"
      [class.border-[var(--color-border)]]="!selected()"
      [class.bg-[var(--color-surface-card)]]="!selected()"
    >
      <div class="space-y-0.5">
        <p class="text-sm font-semibold text-[var(--color-text-primary)]">{{ label() }}</p>
        @if (description()) {
          <p class="text-xs text-[var(--color-text-secondary)]">{{ description() }}</p>
        }
      </div>
      <span
        aria-hidden="true"
        class="inline-flex h-5 w-5 shrink-0 items-center justify-center rounded-full border text-xs font-bold"
        [class.bg-[var(--color-primary)]]="selected()"
        [class.border-[var(--color-primary)]]="selected()"
        [class.text-white]="selected()"
        [class.border-[var(--color-border)]]="!selected()"
      >
        @if (selected()) {
          ✓
        }
      </span>
    </button>
  `,
})
export class UiSelectionCard {
  readonly label = input.required<string>();
  readonly description = input<string | null>(null);
  readonly selected = input(false);
  readonly toggled = output<void>();
}
