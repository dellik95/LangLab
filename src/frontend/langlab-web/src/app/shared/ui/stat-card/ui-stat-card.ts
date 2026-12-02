import { Component, computed, input } from '@angular/core';

export type StatTone = 'primary' | 'warm' | 'success' | 'sky' | 'rose';

const TONE_CLASSES: Readonly<Record<StatTone, string>> = {
  primary: 'bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]',
  warm: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
  success: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
  sky: 'bg-[var(--color-sky-soft)] text-[var(--color-sky)]',
  rose: 'bg-[var(--color-rose-soft)] text-[var(--color-rose)]',
};

@Component({
  selector: 'll-stat-card',
  host: { class: 'block' },
  template: `
    <div
      class="flex items-center gap-3.5 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 shadow-2xs"
    >
      <span
        [class]="iconBoxClasses()"
        class="inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-xl"
        aria-hidden="true"
      >
        <ng-content select="[statIcon]" />
      </span>
      <div class="min-w-0">
        <div class="text-xl font-extrabold tracking-tight text-[var(--color-text-primary)] leading-tight truncate">
          {{ value() }}
        </div>
        <div class="text-xs font-medium text-[var(--color-text-secondary)] mt-0.5 truncate">
          {{ label() }}
        </div>
      </div>
    </div>
  `,
})
export class UiStatCard {
  readonly value = input.required<string | number>();
  readonly label = input.required<string>();
  readonly tone = input<StatTone>('primary');

  protected readonly iconBoxClasses = computed(() => TONE_CLASSES[this.tone()]);
}
