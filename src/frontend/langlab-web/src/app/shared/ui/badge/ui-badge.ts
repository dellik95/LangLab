import { Component, computed, input } from '@angular/core';

export type BadgeTone = 'primary' | 'neutral' | 'success' | 'warning' | 'danger' | 'warm';

const TONE_CLASSES: Readonly<Record<BadgeTone, string>> = {
  primary: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
  neutral: 'bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200',
  success: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
  warning: 'bg-[var(--color-warning-soft)] text-[var(--color-warning)]',
  danger: 'bg-[var(--color-danger-soft)] text-[var(--color-danger)]',
  warm: 'bg-[var(--color-accent-warm-soft)] text-amber-800',
};

@Component({
  selector: 'll-badge',
  template: `
    <span [class]="badgeClasses()">
      <ng-content />
    </span>
  `,
})
export class UiBadge {
  readonly tone = input<BadgeTone>('neutral');

  protected readonly badgeClasses = computed(
    () =>
      `inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-semibold ${TONE_CLASSES[this.tone()]}`,
  );
}
