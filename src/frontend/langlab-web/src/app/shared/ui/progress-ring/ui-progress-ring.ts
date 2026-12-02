import { Component, computed, input } from '@angular/core';

@Component({
  selector: 'll-progress-ring',
  template: `
    <div
      class="relative inline-flex items-center justify-center shrink-0"
      [style.width.px]="size()"
      [style.height.px]="size()"
      role="progressbar"
      [attr.aria-valuenow]="clampedPercent()"
      aria-valuemin="0"
      aria-valuemax="100"
      [attr.aria-label]="ariaLabel()"
    >
      <svg [attr.width]="size()" [attr.height]="size()" class="-rotate-90" aria-hidden="true">
        <circle
          [attr.cx]="center()"
          [attr.cy]="center()"
          [attr.r]="radius()"
          fill="none"
          stroke="var(--color-border)"
          [attr.stroke-width]="strokeWidth()"
        />
        <circle
          [attr.cx]="center()"
          [attr.cy]="center()"
          [attr.r]="radius()"
          fill="none"
          [attr.stroke]="clampedPercent() >= 100 ? 'var(--color-success)' : 'var(--color-primary)'"
          [attr.stroke-width]="strokeWidth()"
          stroke-linecap="round"
          [attr.stroke-dasharray]="circumference()"
          [attr.stroke-dashoffset]="dashOffset()"
          class="transition-all duration-300"
        />
      </svg>
      <span class="absolute inset-0 flex flex-col items-center justify-center leading-none">
        <span
          class="font-extrabold text-[var(--color-text-primary)]"
          [class.text-sm]="size() < 76"
          [class.text-lg]="size() >= 76 && size() < 110"
          [class.text-2xl]="size() >= 110"
        >
          {{ clampedPercent() }}%
        </span>
        @if (caption()) {
          <span class="text-[10px] font-medium text-[var(--color-text-secondary)] mt-0.5">
            {{ caption() }}
          </span>
        }
      </span>
    </div>
  `,
})
export class UiProgressRing {
  readonly percent = input(0);
  readonly size = input(72);
  readonly strokeWidth = input(7);
  readonly caption = input<string | null>(null);
  readonly ariaLabel = input('Progress');

  protected readonly clampedPercent = computed(() => Math.max(0, Math.min(100, Math.round(this.percent()))));
  protected readonly center = computed(() => this.size() / 2);
  protected readonly radius = computed(() => (this.size() - this.strokeWidth()) / 2);
  protected readonly circumference = computed(() => 2 * Math.PI * this.radius());
  protected readonly dashOffset = computed(
    () => this.circumference() * (1 - this.clampedPercent() / 100),
  );
}
