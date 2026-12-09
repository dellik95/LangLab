import { Component, input } from '@angular/core';

@Component({
  selector: 'll-page-header',
  host: { class: 'block' },
  template: `
    <header class="flex flex-wrap items-center justify-between gap-4">
      <div class="flex items-center gap-3.5 min-w-0">
        @if (hasIcon()) {
          <span
            class="inline-flex h-11 w-11 sm:h-12 sm:w-12 shrink-0 items-center justify-center rounded-2xl bg-gradient-to-br from-[var(--color-primary-soft)] to-[var(--color-pastel-lavender)] text-[var(--color-primary-on-soft)] ring-1 ring-inset ring-[var(--color-primary)]/18 [box-shadow:var(--shadow-xs),var(--surface-sheen)]"
            aria-hidden="true"
          >
            <ng-content select="[headerIcon]" />
          </span>
        }
        <div class="space-y-0.5 min-w-0">
          <h1 class="text-xl sm:text-3xl font-extrabold tracking-tight text-[var(--color-text-primary)]">
            {{ title() }}
          </h1>
          @if (subtitle()) {
            <p class="text-xs sm:text-sm text-[var(--color-text-secondary)] max-w-2xl leading-relaxed">
              {{ subtitle() }}
            </p>
          }
        </div>
      </div>

      <div class="flex flex-wrap items-center gap-2.5 min-w-0 max-w-full">
        <ng-content select="[headerActions]" />
      </div>
    </header>
  `,
})
export class UiPageHeader {
  readonly title = input.required<string>();
  readonly subtitle = input<string | null>(null);
  readonly hasIcon = input(true);
}
