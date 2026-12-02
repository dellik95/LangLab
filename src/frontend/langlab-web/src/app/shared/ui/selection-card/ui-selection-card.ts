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
      class="relative w-full h-full text-left rounded-2xl border-2 p-4 transition-all cursor-pointer flex flex-col justify-between gap-2.5 hover:border-[var(--color-primary)]/60"
      [class.border-[var(--color-primary)]]="selected()"
      [class.bg-[var(--color-primary-soft)]]="selected()"
      [class.shadow-xs]="selected()"
      [class.border-[var(--color-border)]]="!selected()"
      [class.bg-[var(--color-surface-card)]]="!selected()"
    >
      <div class="flex items-start justify-between gap-2 w-full">
        @if (icon()) {
          <span
            aria-hidden="true"
            class="inline-flex h-10 w-10 items-center justify-center rounded-xl text-lg"
            [class.bg-[var(--color-primary)]/15]="selected()"
            [class.bg-[var(--color-surface-subtle)]]="!selected()"
          >
            {{ icon() }}
          </span>
        }
        <span
          aria-hidden="true"
          class="ml-auto inline-flex h-5 w-5 shrink-0 items-center justify-center rounded-full border text-xs font-bold transition-colors"
          [class.bg-[var(--color-primary)]]="selected()"
          [class.border-[var(--color-primary)]]="selected()"
          [class.text-white]="selected()"
          [class.border-[var(--color-border)]]="!selected()"
        >
          @if (selected()) {
            ✓
          }
        </span>
      </div>

      <div class="space-y-1">
        <p class="text-sm font-bold text-[var(--color-text-primary)] leading-snug">{{ label() }}</p>
        @if (description()) {
          <p class="text-xs text-[var(--color-text-secondary)] leading-relaxed">{{ description() }}</p>
        }
      </div>
    </button>
  `,
})
export class UiSelectionCard {
  readonly label = input.required<string>();
  readonly description = input<string | null>(null);
  readonly icon = input<string | null>(null);
  readonly selected = input(false);
  readonly toggled = output<void>();
}
