import { Component, computed, input, output } from '@angular/core';
import { IsActiveMatchOptions, Params, RouterLink, RouterLinkActive } from '@angular/router';

export type LinkVariant =
  | 'primary'
  | 'secondary'
  | 'outline'
  | 'soft'
  | 'white'
  | 'ghost-white'
  | 'nav'
  | 'sidebar'
  | 'inline';

export type LinkSize = 'sm' | 'md' | 'lg';

const VARIANT_CLASSES: Readonly<Record<LinkVariant, string>> = {
  primary:
    'inline-flex items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] via-[var(--color-primary)] to-[var(--color-primary-end)] text-white font-bold [box-shadow:var(--shadow-primary-glow)] hover:brightness-105 active:scale-[0.98] transition-all duration-150',
  secondary:
    'inline-flex items-center justify-center gap-2 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] text-[var(--color-text-primary)] font-semibold [box-shadow:var(--shadow-xs),var(--surface-sheen)] hover:border-[var(--color-primary)]/40 hover:bg-[var(--color-primary-soft)]/60 hover:text-[var(--color-primary-on-soft)] active:scale-[0.98] transition-all duration-150',
  outline:
    'inline-flex items-center justify-center gap-2 rounded-xl border border-[var(--color-primary)]/40 bg-[var(--color-surface-card)] text-[var(--color-primary-on-soft)] font-semibold hover:bg-[var(--color-primary-soft)] active:scale-[0.98] transition-all duration-150',
  soft:
    'inline-flex items-center justify-center gap-2 rounded-xl border border-[var(--color-primary)]/25 bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)] font-bold hover:brightness-95 active:scale-[0.98] transition-all duration-150',
  white:
    'inline-flex items-center justify-center gap-2 rounded-xl bg-white text-[#4338CA] font-extrabold shadow-[0_8px_20px_-4px_rgba(15,23,42,0.28)] hover:bg-indigo-50 hover:-translate-y-0.5 active:scale-[0.98] transition-all duration-150',
  'ghost-white':
    'inline-flex items-center justify-center gap-2 rounded-xl border border-white/35 bg-white/12 text-white font-semibold backdrop-blur-xs hover:bg-white/22 active:scale-[0.98] transition-all duration-150',
  nav:
    'text-[var(--color-text-secondary)] hover:text-[var(--color-primary-on-soft)] transition-colors',
  sidebar:
    'group relative flex items-center gap-3 px-3 py-2.5 rounded-xl text-[13.5px] font-medium text-[var(--color-text-secondary)] border border-transparent hover:bg-[var(--color-primary-soft)]/65 hover:text-[var(--color-primary-on-soft)] transition-all duration-150',
  inline:
    'inline-flex items-center gap-1.5 text-[var(--color-primary-on-soft)] font-bold hover:underline underline-offset-4 transition-colors',
};

const ACTIVE_CLASSES: Readonly<Record<LinkVariant, string>> = {
  primary: '',
  secondary: '',
  outline: '',
  soft: '',
  white: '',
  'ghost-white': '',
  nav: 'text-[var(--color-primary-on-soft)] font-semibold border-b-2 border-[var(--color-primary)] py-1',
  sidebar:
    '!bg-[var(--color-primary-soft)] !text-[var(--color-primary-on-soft)] !font-bold !border-[var(--color-primary)]/20 shadow-[0_2px_10px_-3px_rgba(85,72,232,0.22)]',
  inline: '',
};

const SIZE_CLASSES: Readonly<Record<LinkSize, string>> = {
  sm: 'px-3.5 py-2 text-xs',
  md: 'px-4 py-2.5 text-sm',
  lg: 'px-5 py-3 text-base',
};

@Component({
  selector: 'll-link',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <a
      [routerLink]="to()"
      [fragment]="fragment()"
      [queryParams]="queryParams()"
      [routerLinkActive]="activeClass()"
      [routerLinkActiveOptions]="activeOptions()"
      [attr.aria-label]="ariaLabel()"
      [class]="linkClasses()"
      (click)="navigated.emit($event)"
    >
      <ng-content />
    </a>
  `,
})
export class UiLink {
  readonly to = input.required<string | readonly unknown[]>();
  readonly variant = input<LinkVariant>('inline');
  readonly size = input<LinkSize>('md');
  readonly fragment = input<string | undefined>(undefined);
  readonly queryParams = input<Params | null | undefined>(undefined);
  readonly exact = input(false);
  readonly fullWidth = input(false);
  readonly ariaLabel = input<string | null>(null);
  readonly navigated = output<MouseEvent>();

  protected readonly activeClass = computed(() => ACTIVE_CLASSES[this.variant()]);

  protected readonly activeOptions = computed<IsActiveMatchOptions>(() => {
    const hasFragment = Boolean(this.fragment());
    return {
      paths: this.exact() || hasFragment ? 'exact' : 'subset',
      queryParams: 'ignored',
      fragment: this.exact() || hasFragment ? 'exact' : 'ignored',
      matrixParams: 'ignored',
    };
  });

  protected readonly linkClasses = computed(() => {
    const variant = this.variant();
    const usesSizePadding =
      variant === 'primary' ||
      variant === 'secondary' ||
      variant === 'outline' ||
      variant === 'soft' ||
      variant === 'white' ||
      variant === 'ghost-white';
    const size = usesSizePadding ? SIZE_CLASSES[this.size()] : '';
    const width = this.fullWidth() ? 'w-full' : '';
    return `${VARIANT_CLASSES[variant]} ${size} ${width}`.trim();
  });
}
