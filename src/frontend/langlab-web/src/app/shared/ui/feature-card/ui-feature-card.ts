import { Component, computed, input } from '@angular/core';

export type FeatureAccent = 'primary' | 'warm' | 'success';

const ACCENT_CLASSES: Readonly<Record<FeatureAccent, string>> = {
  primary: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
  warm: 'bg-[var(--color-accent-warm-soft)] text-amber-700',
  success: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
};

@Component({
  selector: 'll-feature-card',
  template: `
    <article
      class="h-full rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-6 shadow-2xs hover:shadow-sm transition-shadow space-y-3"
    >
      <div
        [class]="badgeClasses()"
        class="inline-flex h-11 w-11 items-center justify-center rounded-xl text-base font-bold"
        aria-hidden="true"
      >
        <ng-content select="[featureIcon]" />
      </div>
      <h3 class="text-base font-bold text-[var(--color-text-primary)]">
        {{ title() }}
      </h3>
      <p class="text-sm text-[var(--color-text-secondary)] leading-relaxed">
        {{ description() }}
      </p>
    </article>
  `,
})
export class UiFeatureCard {
  readonly title = input.required<string>();
  readonly description = input.required<string>();
  readonly accent = input<FeatureAccent>('primary');

  protected readonly badgeClasses = computed(() => ACCENT_CLASSES[this.accent()]);
}
