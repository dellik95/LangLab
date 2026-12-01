import { Component, computed, input, output } from '@angular/core';

export type ButtonVariant = 'primary' | 'secondary' | 'ghost' | 'danger';
export type ButtonSize = 'sm' | 'md' | 'lg';

const VARIANT_CLASSES: Readonly<Record<ButtonVariant, string>> = {
  primary:
    'bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] text-white hover:from-[var(--color-primary)] hover:to-[var(--color-primary-hover)] shadow-sm',
  secondary:
    'bg-[var(--color-surface-card)] text-[var(--color-text-primary)] border border-[var(--color-border)] hover:bg-[var(--color-primary-soft)]',
  ghost:
    'bg-transparent text-[var(--color-text-primary)] hover:bg-[var(--color-primary-soft)]',
  danger: 'bg-[var(--color-danger)] text-white hover:opacity-90 shadow-sm',
};

const SIZE_CLASSES: Readonly<Record<ButtonSize, string>> = {
  sm: 'px-3 py-1.5 text-xs',
  md: 'px-4 py-2 text-sm',
  lg: 'px-5 py-2.5 text-base',
};

@Component({
  selector: 'll-button',
  template: `
    <button
      [type]="type()"
      [disabled]="disabled() || loading()"
      [attr.aria-busy]="loading()"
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
  readonly clicked = output<MouseEvent>();

  protected readonly buttonClasses = computed(() => {
    const base =
      'inline-flex items-center justify-center gap-2 rounded-xl font-semibold transition-all cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed';
    const width = this.fullWidth() ? 'w-full' : '';
    return `${base} ${VARIANT_CLASSES[this.variant()]} ${SIZE_CLASSES[this.size()]} ${width}`.trim();
  });
}
