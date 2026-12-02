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
    'inline-flex items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] text-white font-semibold shadow-xs hover:opacity-95 transition-opacity',
  secondary:
    'inline-flex items-center justify-center gap-2 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] text-[var(--color-text-primary)] font-semibold hover:bg-[var(--color-primary-soft)] hover:text-[var(--color-primary)] transition-colors',
  outline:
    'inline-flex items-center justify-center gap-2 rounded-xl border border-[var(--color-primary)]/40 bg-[var(--color-surface-card)] text-[var(--color-primary-on-soft)] font-semibold hover:bg-[var(--color-primary-soft)] transition-colors',
  soft:
    'inline-flex items-center justify-center gap-2 rounded-xl border border-[var(--color-primary)]/35 bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)] font-bold hover:opacity-90 transition-opacity',
  white:
    'inline-flex items-center justify-center gap-2 rounded-xl bg-white text-[#493FD4] font-bold shadow-sm hover:bg-indigo-50 transition-colors',
  'ghost-white':
    'inline-flex items-center justify-center gap-2 rounded-xl border border-white/40 bg-white/10 text-white font-semibold hover:bg-white/20 transition-colors',
  nav:
    'text-[var(--color-text-secondary)] hover:text-[var(--color-primary-on-soft)] transition-colors',
  sidebar:
    'flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-sm font-medium text-[var(--color-text-secondary)] hover:bg-[var(--color-primary-soft)] hover:text-[var(--color-primary-on-soft)] transition-colors',
  inline:
    'inline-flex items-center gap-1.5 text-[var(--color-primary-on-soft)] font-semibold hover:underline underline-offset-2 transition-colors',
};

const ACTIVE_CLASSES: Readonly<Record<LinkVariant, string>> = {
  primary: '',
  secondary: '',
  outline: '',
  soft: '',
  white: '',
  'ghost-white': '',
  nav: 'text-[var(--color-primary-on-soft)] font-semibold border-b-2 border-[var(--color-primary)] py-1',
  sidebar: 'bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)] font-semibold',
  inline: '',
};

const SIZE_CLASSES: Readonly<Record<LinkSize, string>> = {
  sm: 'px-3 py-1.5 text-xs',
  md: 'px-4 py-2 text-sm',
  lg: 'px-5 py-2.5 text-base',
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
