import { Component, input, model } from '@angular/core';

export interface PillOption {
  readonly value: string;
  readonly label: string;
}

@Component({
  selector: 'll-pill-filter',
  template: `
    <div role="group" [attr.aria-label]="ariaLabel()" class="flex flex-wrap gap-2">
      @for (option of options(); track option.value) {
        <button
          type="button"
          [attr.aria-pressed]="selected() === option.value"
          (click)="selected.set(option.value)"
          class="rounded-full px-3.5 py-1.5 text-xs font-semibold transition-colors cursor-pointer border"
          [class.bg-[var(--color-primary-solid)]]="selected() === option.value"
          [class.text-white]="selected() === option.value"
          [class.border-[var(--color-primary)]]="selected() === option.value"
          [class.bg-[var(--color-surface-card)]]="selected() !== option.value"
          [class.text-[var(--color-text-secondary)]]="selected() !== option.value"
          [class.border-[var(--color-border)]]="selected() !== option.value"
        >
          {{ option.label }}
        </button>
      }
    </div>
  `,
})
export class UiPillFilter {
  readonly ariaLabel = input.required<string>();
  readonly options = input.required<readonly PillOption[]>();
  readonly selected = model<string>('');
}
