import { Component, computed, input, output } from '@angular/core';

export type ButtonVariant = 'primary' | 'secondary' | 'ghost' | 'danger';
export type ButtonSize = 'sm' | 'md' | 'lg';

const VARIANT_CLASSES: Readonly<Record<ButtonVariant, string>> = {
  primary:
    'bg-gradient-to-r from-[var(--color-primary-solid)] to-[var(--color-primary-end)] text-[var(--color-on-primary-solid)] hover:brightness-95 [box-shadow:var(--shadow-primary-glow)] active:scale-[0.98]',
  secondary:
    'bg-[var(--color-surface-card)] text-[var(--color-text-primary)] border border-[var(--color-border)] [box-shadow:var(--shadow-xs),var(--surface-sheen)] hover:border-[var(--color-primary)]/40 hover:bg-[var(--color-primary-soft)]/55 active:scale-[0.98]',
  ghost:
    'bg-transparent text-[var(--color-text-primary)] hover:bg-[var(--color-primary-soft)] active:scale-[0.98]',
  danger:
    'bg-[var(--color-danger-solid)] text-white hover:brightness-95 shadow-sm active:scale-[0.98]',
};

const SIZE_CLASSES: Readonly<Record<ButtonSize, string>> = {
  sm: 'px-3.5 py-2 text-xs',
  md: 'px-4 py-2.5 text-sm',
  lg: 'px-5 py-3 text-base',
};

@Component({
  selector: 'll-button',
  template: `
    <button
      [type]="type()"
      [disabled]="disabled() || loading()"
      [attr.aria-busy]="loading()"
      [attr.aria-label]="ariaLabel()"
      [class]="buttonClasses()"
      (click)="clicked.emit($event)"
    >
      @if (loading()) {
        <span
          aria-hidden="true"
          class="inline-block h-4 w-4 animate-spin rounded-full border-2 border-current border-t-transparent"
        ></span>
      }
      <ng-content />
    </button>
  `,
})
export class UiButton {
  readonly variant = input<ButtonVariant>('primary');
  readonly size = input<ButtonSize>('md');
  readonly type = input<'button' | 'submit' | 'reset'>('button');
  readonly disabled = input(false);
  readonly loading = input(false);
  readonly fullWidth = input(false);
  readonly ariaLabel = input<string | null>(null);
  readonly clicked = output<MouseEvent>();

  protected readonly buttonClasses = computed(() => {
    const base =
      'inline-flex items-center justify-center gap-2 rounded-xl font-bold transition-all duration-150 cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed disabled:active:scale-100';
    const width = this.fullWidth() ? 'w-full' : '';
    return `${base} ${VARIANT_CLASSES[this.variant()]} ${SIZE_CLASSES[this.size()]} ${width}`.trim();
  });
}
