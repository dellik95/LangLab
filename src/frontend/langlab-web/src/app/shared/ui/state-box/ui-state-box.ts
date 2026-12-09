import { Component, input, output } from '@angular/core';
import { UiButton } from '../button/ui-button';

export type UiStateKind = 'loading' | 'empty' | 'error';

@Component({
  selector: 'll-state-box',
  host: { class: 'block' },
  imports: [UiButton],
  template: `
    <div
      role="status"
      aria-live="polite"
      class="rounded-2xl border border-dashed border-[var(--color-border)] bg-[var(--color-surface-card)] p-8 text-center space-y-3"
    >
      @if (kind() === 'loading') {
        <div
          aria-hidden="true"
          class="mx-auto h-8 w-8 animate-spin rounded-full border-3 border-[var(--color-primary)] border-t-transparent"
        ></div>
      }
      <h2 class="text-base font-semibold text-[var(--color-text-primary)]">{{ title() }}</h2>
      @if (description()) {
        <p class="text-sm text-[var(--color-text-secondary)] max-w-md mx-auto">
          {{ description() }}
        </p>
      }
      @if (actionLabel()) {
        <div class="pt-1">
          <ll-button variant="secondary" (clicked)="action.emit()">
            {{ actionLabel() }}
          </ll-button>
        </div>
      }
    </div>
  `,
})
export class UiStateBox {
  readonly kind = input<UiStateKind>('empty');
  readonly title = input.required<string>();
  readonly description = input<string | null>(null);
  readonly actionLabel = input<string | null>(null);
  readonly action = output<void>();
}
