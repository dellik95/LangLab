import { Component, computed, input } from '@angular/core';

export type StatTone = 'primary' | 'warm' | 'success' | 'sky' | 'rose';

const TONE_ICON_CLASSES: Readonly<Record<StatTone, string>> = {
  primary:
    'bg-gradient-to-br from-[var(--color-primary-soft)] to-[var(--color-pastel-lavender)] text-[var(--color-primary-on-soft)] ring-1 ring-inset ring-[var(--color-primary)]/18',
  warm:
    'bg-gradient-to-br from-[var(--color-accent-warm-soft)] to-[var(--color-pastel-warm)] text-[var(--color-accent-warm-text)] ring-1 ring-inset ring-[var(--color-accent-warm)]/25',
  success:
    'bg-gradient-to-br from-[var(--color-success-soft)] to-[var(--color-pastel-mint)] text-[var(--color-success)] ring-1 ring-inset ring-[var(--color-success)]/20',
  sky:
    'bg-gradient-to-br from-[var(--color-sky-soft)] to-[var(--color-pastel-sky)] text-[var(--color-sky)] ring-1 ring-inset ring-[var(--color-sky)]/20',
  rose:
    'bg-gradient-to-br from-[var(--color-rose-soft)] to-[var(--color-surface-subtle)] text-[var(--color-rose)] ring-1 ring-inset ring-[var(--color-rose)]/20',
};

const TONE_ACCENT_BAR: Readonly<Record<StatTone, string>> = {
  primary: 'from-[var(--color-primary-start)]/75 via-[var(--color-primary)]/45 to-transparent',
  warm: 'from-[#F59E0B]/80 via-[#F97316]/45 to-transparent',
  success: 'from-[#16A34A]/75 via-[#10B981]/40 to-transparent',
  sky: 'from-[#0284C7]/75 via-[#38BDF8]/40 to-transparent',
  rose: 'from-[#E11D48]/75 via-[#F472B6]/40 to-transparent',
};

@Component({
  selector: 'll-stat-card',
  host: { class: 'block' },
  template: `
    <div
      class="group relative overflow-hidden flex items-center gap-2.5 sm:gap-3.5 rounded-2xl ll-surface-card p-3 sm:p-4 transition-all duration-200 hover:-translate-y-0.5 hover:[box-shadow:var(--shadow-card-hover),var(--surface-sheen)]"
    >
      <span
        [class]="'pointer-events-none absolute inset-x-0 top-0 h-[2.5px] bg-gradient-to-r opacity-75 ' + accentBarClasses()"
        aria-hidden="true"
      ></span>

      <span
        [class]="iconBoxClasses()"
        class="inline-flex h-9 w-9 sm:h-11 sm:w-11 shrink-0 items-center justify-center rounded-xl shadow-xs transition-transform duration-200 group-hover:scale-105"
        aria-hidden="true"
      >
        <ng-content select="[statIcon]" />
      </span>
      <div class="min-w-0 flex-1">
        <div
          class="text-base sm:text-xl font-extrabold tracking-tight tabular-nums text-[var(--color-text-primary)] leading-tight truncate"
        >
          {{ value() }}
        </div>
        <div class="text-[11px] sm:text-xs font-semibold text-[var(--color-text-secondary)] mt-0.5 leading-snug line-clamp-2">
          {{ label() }}
        </div>
        <ng-content select="[statFooter]" />
      </div>
    </div>
  `,
})
export class UiStatCard {
  readonly value = input.required<string | number>();
  readonly label = input.required<string>();
  readonly tone = input<StatTone>('primary');

  protected readonly iconBoxClasses = computed(() => TONE_ICON_CLASSES[this.tone()]);
  protected readonly accentBarClasses = computed(() => TONE_ACCENT_BAR[this.tone()]);
}
