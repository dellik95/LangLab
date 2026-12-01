import { NgTemplateOutlet } from '@angular/common';
import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';

let nextLogoGradId = 0;

@Component({
  selector: 'll-brand-logo',
  imports: [NgTemplateOutlet, RouterLink],
  template: `
    <ng-template #brandMark>
      <svg
        width="32"
        height="32"
        viewBox="0 0 36 36"
        fill="none"
        aria-hidden="true"
        class="shrink-0"
      >
        <rect width="36" height="36" rx="11" [attr.fill]="'url(#' + gradId + ')'" />
        <path
          d="M14.5 9.5H21.5M15.8 9.5V15.2L11.3 23.2C10.7 24.3 11.5 25.7 12.8 25.7H23.2C24.5 25.7 25.3 24.3 24.7 23.2L20.2 15.2V9.5"
          stroke="white"
          stroke-width="2.1"
          stroke-linecap="round"
          stroke-linejoin="round"
        />
        <path
          d="M13.2 21.5C15.4 20.4 17.6 22.4 22.8 21.3L24 23.5C24.3 24.1 23.9 24.8 23.2 24.8H12.8C12.1 24.8 11.7 24.1 12 23.5L13.2 21.5Z"
          fill="#FBBF24"
        />
        <defs>
          <linearGradient [attr.id]="gradId" x1="0" y1="0" x2="36" y2="36" gradientUnits="userSpaceOnUse">
            <stop stop-color="#6C5CE7" />
            <stop offset="1" stop-color="#5B4FE9" />
          </linearGradient>
        </defs>
      </svg>
      <span class="flex flex-col leading-tight">
        <span class="text-lg font-extrabold tracking-tight">
          <span
            [class.text-white]="theme() === 'dark'"
            [class.text-[var(--color-text-primary)]]="theme() === 'light'"
          >Lang</span><span class="text-[var(--color-primary-on-soft)]">Lab</span>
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
    </ng-template>

    @if (link(); as target) {
      <a
        [routerLink]="target"
        (click)="navigated.emit($event)"
        class="inline-flex items-center gap-2.5 select-none rounded-xl focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-primary)]"
      >
        <ng-container *ngTemplateOutlet="brandMark" />
      </a>
    } @else {
      <span class="inline-flex items-center gap-2.5 select-none">
        <ng-container *ngTemplateOutlet="brandMark" />
      </span>
    }
  `,
})
export class BrandLogo {
  readonly theme = input<'light' | 'dark'>('light');
  readonly subtitle = input<string | null>(null);
  readonly link = input<string | readonly unknown[] | null>(null);
  readonly navigated = output<MouseEvent>();
  protected readonly gradId = `ll-logo-grad-${++nextLogoGradId}`;
}
