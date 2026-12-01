import { Component, input } from '@angular/core';

@Component({
  selector: 'll-brand-logo',
  template: `
    <span class="inline-flex items-center gap-2.5 select-none">
      <svg
        width="30"
        height="26"
        viewBox="0 0 30 26"
        fill="none"
        aria-hidden="true"
        class="shrink-0"
      >
        <rect x="1" y="13" width="4" height="11" rx="2" fill="#F59E0B" />
        <rect x="7" y="7" width="4" height="17" rx="2" fill="#F97316" />
        <rect x="13" y="2" width="4" height="22" rx="2" fill="#EC4899" />
        <rect x="19" y="8" width="4" height="16" rx="2" fill="#7C3AED" />
        <rect x="25" y="12" width="4" height="12" rx="2" fill="#5B50E8" />
      </svg>
      <span class="flex flex-col leading-tight">
        <span
          class="text-lg font-extrabold tracking-tight"
          [class.text-white]="theme() === 'dark'"
          [class.text-[var(--color-text-primary)]]="theme() === 'light'"
        >
          LangLab
        </span>
        @if (subtitle()) {
          <span
            class="text-[11px] font-medium"
            [class.text-indigo-200]="theme() === 'dark'"
            [class.text-[var(--color-text-secondary)]]="theme() === 'light'"
          >
            {{ subtitle() }}
          </span>
        }
      </span>
    </span>
  `,
})
export class BrandLogo {
  readonly theme = input<'light' | 'dark'>('light');
  readonly subtitle = input<string | null>(null);
}
