import { Component, computed, input } from '@angular/core';

export type BadgeTone = 'primary' | 'neutral' | 'success' | 'warning' | 'danger' | 'warm' | 'sky' | 'rose';

const TONE_CLASSES: Readonly<Record<BadgeTone, string>> = {
  primary: 'bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]',
  neutral: 'bg-[var(--color-surface-subtle)] text-[var(--color-text-secondary)]',
  success: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
  warning: 'bg-[var(--color-warning-soft)] text-[var(--color-warning)]',
  danger: 'bg-[var(--color-danger-soft)] text-[var(--color-danger)]',
  warm: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
  sky: 'bg-[var(--color-sky-soft)] text-[var(--color-sky)]',
  rose: 'bg-[var(--color-rose-soft)] text-[var(--color-rose)]',
};

@Component({
  selector: 'll-badge',
  template: `
    <span [class]="badgeClasses()">
      @if (dot()) {
        <span class="h-1.5 w-1.5 rounded-full bg-current" aria-hidden="true"></span>
      }
      <ng-content />
    </span>
  `,
})
export class UiBadge {
  readonly tone = input<BadgeTone>('neutral');
  readonly dot = input(false);

  protected readonly badgeClasses = computed(
    () =>
      `inline-flex items-center gap-1.5 whitespace-nowrap shrink-0 rounded-full px-2.5 py-0.5 text-xs font-semibold ${TONE_CLASSES[this.tone()]}`,
  );
}
