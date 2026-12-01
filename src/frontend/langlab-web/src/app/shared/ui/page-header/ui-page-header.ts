import { Component, input } from '@angular/core';

@Component({
  selector: 'll-page-header',
  host: { class: 'block' },
  template: `
    <header class="flex flex-wrap items-center justify-between gap-4">
      <div class="flex items-center gap-3.5 min-w-0">
        @if (hasIcon()) {
          <span
            class="inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]"
            aria-hidden="true"
          >
            <ng-content select="[headerIcon]" />
          </span>
        }
        <div class="space-y-1 min-w-0">
          <h1 class="text-2xl sm:text-3xl font-extrabold tracking-tight text-[var(--color-text-primary)]">
            {{ title() }}
          </h1>
          @if (subtitle()) {
            <p class="text-sm text-[var(--color-text-secondary)] max-w-2xl">
              {{ subtitle() }}
            </p>
          }
        </div>
      </div>

      <div class="flex items-center gap-2.5 shrink-0">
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
