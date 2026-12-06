import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';

let nextLogoGradId = 0;

@Component({
  selector: 'll-brand-logo',
  imports: [NgTemplateOutlet, RouterLink],
  template: `
    <ng-template #brandMark>
      <span
        class="relative inline-flex shrink-0 items-center justify-center rounded-[13px] transition-transform duration-200 group-hover:scale-[1.05] group-active:scale-[0.97]"
        [class.h-8]="size() === 'sm'"
        [class.w-8]="size() === 'sm'"
        [class.h-9]="size() === 'md'"
        [class.w-9]="size() === 'md'"
        [class.h-11]="size() === 'lg'"
        [class.w-11]="size() === 'lg'"
        style="box-shadow: 0 6px 16px -4px rgba(200, 75, 36, 0.45), 0 2px 4px rgba(67, 20, 7, 0.16);"
      >
        <svg
          [attr.width]="iconPx()"
          [attr.height]="iconPx()"
          viewBox="0 0 44 44"
          fill="none"
          aria-hidden="true"
          class="block h-full w-full"
        >
          <defs>
            <!-- Sunny Spanish Terracotta-to-Saffron Squircle Backdrop -->
            <linearGradient [attr.id]="bgGradId" x1="2" y1="2" x2="42" y2="43" gradientUnits="userSpaceOnUse">
              <stop offset="0%" stop-color="#B9382C" />
              <stop offset="52%" stop-color="#D95B2B" />
              <stop offset="100%" stop-color="#F59E0B" />
            </linearGradient>

            <!-- Soft Specular Sunlight Bloom Top-Left -->
            <radialGradient [attr.id]="glowGradId" cx="0" cy="0" r="1" gradientUnits="userSpaceOnUse" gradientTransform="translate(12 9) rotate(48) scale(26)">
              <stop offset="0%" stop-color="#FFFBEB" stop-opacity="0.38" />
              <stop offset="55%" stop-color="#FDE68A" stop-opacity="0.1" />
              <stop offset="100%" stop-color="#FFFFFF" stop-opacity="0" />
            </radialGradient>

            <!-- Warm Golden-Honey Elixir Gradient -->
            <linearGradient [attr.id]="elixirGradId" x1="13" y1="24" x2="31" y2="35" gradientUnits="userSpaceOnUse">
              <stop offset="0%" stop-color="#FEF9C3" />
              <stop offset="55%" stop-color="#FDE047" />
              <stop offset="100%" stop-color="#F59E0B" />
            </linearGradient>

            <!-- Crisp Spark Accent -->
            <linearGradient [attr.id]="sparkGradId" x1="27" y1="7" x2="37" y2="17" gradientUnits="userSpaceOnUse">
              <stop offset="0%" stop-color="#FEF3C7" />
              <stop offset="100%" stop-color="#67E8F9" />
            </linearGradient>
          </defs>

          <!-- Layered Squircle Base -->
          <rect x="0.5" y="0.5" width="43" height="43" rx="13" [attr.fill]="'url(#' + bgGradId + ')'" />
          <rect x="0.5" y="0.5" width="43" height="43" rx="13" [attr.fill]="'url(#' + glowGradId + ')'" />
          <!-- Inner Glass Rim Highlight -->
          <rect x="1.25" y="1.25" width="41.5" height="41.5" rx="12.25" stroke="white" stroke-opacity="0.24" stroke-width="1" />

          <!-- Translucent Flask-Speech-Bubble Fusion Body -->
          <path
            d="M17.5 11.5H26.5M19.2 11.5V17.8L12.3 29.1C11.4 30.6 12.5 32.5 14.3 32.5H20.8L24.2 35.6C24.7 36 25.4 35.7 25.4 35V32.5H29.7C31.5 32.5 32.6 30.6 31.7 29.1L24.8 17.8V11.5"
            fill="white"
            fill-opacity="0.14"
            stroke="white"
            stroke-width="2.1"
            stroke-linecap="round"
            stroke-linejoin="round"
          />

          <!-- Glowing Elixir Wave Inside Flask -->
          <path
            d="M15.1 26.2C17.8 24.7 20.6 27.6 23.6 26.5C25.8 25.7 27.4 25.2 28.9 26.1L30.4 28.7C30.9 29.6 30.2 30.8 29.1 30.8H14.9C13.8 30.8 13.1 29.6 13.6 28.7L15.1 26.2Z"
            [attr.fill]="'url(#' + elixirGradId + ')'"
          />

          <!-- Crisp Glass Highlight Reflection on Flask Neck & Side -->
          <path
            d="M16.2 25.1L19.5 19.6"
            stroke="white"
            stroke-opacity="0.65"
            stroke-width="1.35"
            stroke-linecap="round"
          />

          <!-- Floating Discovery Bubbles inside Elixir -->
          <circle cx="20.4" cy="28.3" r="1.15" fill="#FFFBEB" fill-opacity="0.92" />
          <circle cx="25.6" cy="28.9" r="0.85" fill="#FFFBEB" fill-opacity="0.85" />
          <circle cx="22.8" cy="23.2" r="1.25" fill="#67E8F9" fill-opacity="0.95" />

          <!-- Four-Point Language/AI Sparkle Top-Right -->
          <path
            d="M32.5 8.5L33.55 11.45L36.5 12.5L33.55 13.55L32.5 16.5L31.45 13.55L28.5 12.5L31.45 11.45L32.5 8.5Z"
            [attr.fill]="'url(#' + sparkGradId + ')'"
          />
        </svg>
      </span>

      @if (showWordmark()) {
        <span class="flex flex-col leading-tight">
          <span
            class="font-extrabold tracking-tight"
            [class.text-base]="size() === 'sm'"
            [class.text-[19px]]="size() === 'md'"
            [class.text-2xl]="size() === 'lg'"
          >
            <span
              [class.text-white]="theme() === 'dark'"
              [class.text-[var(--color-text-primary)]]="theme() === 'light'"
            >Lang</span><span
              class="bg-clip-text text-transparent bg-gradient-to-r"
              [class.from-[var(--color-primary-on-soft)]]="theme() === 'light'"
              [class.to-[var(--color-primary-end)]]="theme() === 'light'"
              [class.from-[#C7D2FE]]="theme() === 'dark'"
              [class.to-[#FDE68A]]="theme() === 'dark'"
            >Lab</span>
          </span>
          @if (subtitle()) {
            <span
              class="text-[11px] font-semibold tracking-wide"
              [class.text-indigo-200]="theme() === 'dark'"
              [class.text-[var(--color-text-secondary)]]="theme() === 'light'"
            >
              {{ subtitle() }}
            </span>
          }
        </span>
      }
    </ng-template>

    @if (link(); as target) {
      <a
        [routerLink]="target"
        (click)="navigated.emit($event)"
        class="group inline-flex items-center gap-2.5 select-none rounded-xl focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-primary)]"
      >
        <ng-container *ngTemplateOutlet="brandMark" />
      </a>
    } @else {
      <span class="group inline-flex items-center gap-2.5 select-none">
        <ng-container *ngTemplateOutlet="brandMark" />
      </span>
    }
  `,
})
export class BrandLogo {
  readonly theme = input<'light' | 'dark'>('light');
  readonly size = input<'sm' | 'md' | 'lg'>('md');
  readonly showWordmark = input(true);
  readonly subtitle = input<string | null>(null);
  readonly link = input<string | readonly unknown[] | null>(null);
  readonly navigated = output<MouseEvent>();

  private readonly uid = ++nextLogoGradId;
  protected readonly bgGradId = `ll-logo-bg-${this.uid}`;
  protected readonly glowGradId = `ll-logo-glow-${this.uid}`;
  protected readonly elixirGradId = `ll-logo-elixir-${this.uid}`;
  protected readonly sparkGradId = `ll-logo-spark-${this.uid}`;

  protected readonly iconPx = computed(() => {
    switch (this.size()) {
      case 'sm':
        return 32;
      case 'lg':
        return 44;
      default:
        return 36;
    }
  });
}
