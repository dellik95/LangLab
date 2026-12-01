import { Component, computed, input } from '@angular/core';

export type ProgressBarTone = 'primary' | 'success' | 'sky' | 'warm' | 'danger';

const FILL_TONES: Readonly<Record<ProgressBarTone, string>> = {
  primary: 'bg-[var(--color-primary)]',
  success: 'bg-[var(--color-success)]',
  sky: 'bg-[#0EA5E9]',
  warm: 'bg-[var(--color-accent-warm)]',
  danger: 'bg-[var(--color-danger)]',
};

@Component({
  selector: 'll-progress-bar',
  host: { class: 'block' },
  template: `
    <div class="space-y-1.5">
      @if (label() || valueText()) {
        <div class="flex items-center justify-between gap-2 text-xs">
          @if (label()) {
            <span class="font-semibold text-[var(--color-text-primary)]">{{ label() }}</span>
          }
          @if (valueText()) {
            <span class="font-bold text-[var(--color-text-secondary)]">{{ valueText() }}</span>
          }
        </div>
      }
      <div
        class="w-full rounded-full bg-[var(--color-surface-subtle)] overflow-hidden"
        [class.h-2]="size() === 'sm'"
        [class.h-2.5]="size() === 'md'"
        role="progressbar"
        [attr.aria-valuenow]="clampedPercent()"
        aria-valuemin="0"
        aria-valuemax="100"
        [attr.aria-label]="ariaLabel() || label() || 'Progress'"
      >
        <div
          class="h-full rounded-full transition-all duration-300"
          [class]="fillClass()"
          [style.width.%]="clampedPercent()"
        ></div>
      </div>
    </div>
  `,
})
export class UiProgressBar {
  readonly percent = input(0);
  readonly tone = input<ProgressBarTone>('primary');
  readonly customBarClass = input<string | null>(null);
  readonly size = input<'sm' | 'md'>('sm');
  readonly label = input<string | null>(null);
  readonly valueText = input<string | null>(null);
  readonly ariaLabel = input<string | null>(null);

  protected readonly clampedPercent = computed(() =>
    Math.max(0, Math.min(100, Math.round(this.percent()))),
  );
  protected readonly fillClass = computed(
    () => this.customBarClass() || FILL_TONES[this.tone()],
  );
}
