import { Component, computed, input } from '@angular/core';

export type CardVariant = 'default' | 'elevated' | 'tinted' | 'glass';

@Component({
  selector: 'll-card',
  host: { class: 'block min-w-0' },
  template: `
    <div [class]="cardClasses()">
      <ng-content />
    </div>
  `,
})
export class UiCard {
  readonly padding = input<'none' | 'sm' | 'md' | 'lg'>('md');
  readonly interactive = input(false);
  readonly variant = input<CardVariant>('default');

  protected readonly cardClasses = computed(() => {
    const padMap = { none: '', sm: 'p-4', md: 'p-5 sm:p-6', lg: 'p-5 sm:p-7' } as const;
    const variantMap: Readonly<Record<CardVariant, string>> = {
      default: 'll-surface-card',
      elevated:
        'border border-[var(--color-border)] bg-[var(--color-surface-elevated)] [box-shadow:var(--shadow-elevated),var(--surface-sheen)]',
      tinted:
        'border border-[var(--color-border)] bg-gradient-to-br from-[var(--color-surface-card)] via-[var(--color-surface-card)] to-[var(--color-pastel-lavender)] [box-shadow:var(--shadow-card),var(--surface-sheen)]',
      glass:
        'border border-[var(--color-border)] ll-frosted-bar [box-shadow:var(--shadow-card),var(--surface-sheen)]',
    };
    const hover = this.interactive() ? 'll-surface-interactive cursor-pointer' : '';
    return `rounded-2xl ${variantMap[this.variant()]} ${padMap[this.padding()]} ${hover}`.trim();
  });
}
