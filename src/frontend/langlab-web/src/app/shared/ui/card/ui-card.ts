import { Component, computed, input } from '@angular/core';

@Component({
  selector: 'll-card',
  host: { class: 'block' },
  template: `
    <div [class]="cardClasses()">
      <ng-content />
    </div>
  `,
})
export class UiCard {
  readonly padding = input<'none' | 'sm' | 'md' | 'lg'>('md');
  readonly interactive = input(false);

  protected readonly cardClasses = computed(() => {
    const padMap = { none: '', sm: 'p-4', md: 'p-6', lg: 'p-8' } as const;
    const hover = this.interactive()
      ? 'hover:border-[var(--color-primary)] hover:shadow-md transition-all'
      : '';
    return `rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] shadow-xs ${padMap[this.padding()]} ${hover}`.trim();
  });
}
