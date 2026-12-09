import { Component, computed, input, output } from '@angular/core';

export type AlertTone = 'info' | 'success' | 'warning' | 'error';

const ALERT_CLASSES: Readonly<Record<AlertTone, string>> = {
  info: 'border-[var(--color-primary)]/30 bg-[var(--color-primary-soft)] text-[var(--color-text-primary)]',
  success: 'border-[var(--color-success)]/30 bg-[var(--color-success-soft)] text-[var(--color-text-primary)]',
  warning: 'border-[var(--color-warning)]/30 bg-[var(--color-warning-soft)] text-[var(--color-text-primary)]',
  error: 'border-[var(--color-danger)]/35 bg-[var(--color-danger-soft)] text-[var(--color-text-primary)]',
};

@Component({
  selector: 'll-alert',
  host: { class: 'block' },
  template: `
    <div
      [attr.role]="tone() === 'error' ? 'alert' : 'status'"
      [attr.aria-live]="tone() === 'error' ? 'assertive' : 'polite'"
      [class]="containerClasses()"
    >
      <div class="flex-1 space-y-1">
        @if (title()) {
          <p class="font-semibold text-sm">{{ title() }}</p>
        }
        <p class="text-sm">{{ message() }}</p>
        @if (traceId()) {
          <p class="text-xs opacity-75 font-mono">traceId: {{ traceId() }}</p>
        }
      </div>
      @if (actionLabel()) {
        <button
          type="button"
          (click)="action.emit()"
          class="shrink-0 rounded-lg border border-current px-3 py-1 text-xs font-semibold hover:opacity-80 cursor-pointer"
        >
          {{ actionLabel() }}
        </button>
      }
    </div>
  `,
})
export class UiAlert {
  readonly tone = input<AlertTone>('info');
  readonly title = input<string | null>(null);
  readonly message = input.required<string>();
  readonly traceId = input<string | null>(null);
  readonly actionLabel = input<string | null>(null);
  readonly action = output<void>();

  protected readonly containerClasses = computed(
    () =>
      `flex items-start justify-between gap-4 rounded-xl border p-4 ${ALERT_CLASSES[this.tone()]}`,
  );
}
