import { Component, input, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon, type UiIconName } from '../icon/ui-icon';
import { UiRichText } from '../rich-text/ui-rich-text';
import type { HandbookAccordionItem } from './handbook.models';

@Component({
  selector: 'll-handbook-accordion-block',
  imports: [TranslatePipe, UiIcon, UiRichText],
  host: { class: 'block min-w-0' },
  template: `
    <div class="rounded-3xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 sm:p-6 shadow-2xs space-y-3 text-left">
      @if (heading()) {
        <div class="flex items-center gap-2.5 pb-2 border-b border-[var(--color-border)]">
          <span class="inline-flex h-8 w-8 shrink-0 items-center justify-center rounded-xl bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]">
            <ll-icon [name]="customIcon() ?? 'list'" [size]="16" />
          </span>
          <h3 class="text-base sm:text-lg font-extrabold text-[var(--color-text-primary)]">
            {{ heading() }}
          </h3>
        </div>
      }

      <div class="space-y-2">
        @for (item of items(); track $index; let idx = $index) {
          @let isOpen = openSet().has(idx);
          <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] overflow-hidden">
            <button
              type="button"
              (click)="toggle(idx)"
              [attr.aria-expanded]="isOpen"
              class="w-full flex items-center justify-between gap-3 px-4 py-3 text-left hover:bg-[var(--color-surface-subtle)]/50 transition-colors cursor-pointer"
            >
              <span class="flex items-center gap-2.5 min-w-0">
                <span class="inline-flex h-7 w-7 shrink-0 items-center justify-center rounded-lg bg-[var(--color-surface-card)] border border-[var(--color-border)] text-[var(--color-primary)]">
                  <ll-icon [name]="itemIcon(item.icon)" [size]="14" />
                </span>
                <span class="text-sm font-bold text-[var(--color-text-primary)]">
                  {{ item.title || ('builder.accordionItemPlaceholder' | t: { index: idx + 1 }) }}
                </span>
              </span>
              <ll-icon
                name="chevron-down"
                [size]="16"
                class="shrink-0 text-[var(--color-text-secondary)] transition-transform"
                [class.rotate-180]="isOpen"
              />
            </button>
            @if (isOpen) {
              <div class="px-4 pb-4 pt-1 border-t border-[var(--color-border)]/60 text-xs sm:text-sm text-[var(--color-text-secondary)] leading-relaxed">
                <ll-rich-text [content]="item.body" />
              </div>
            }
          </div>
        }
      </div>
    </div>
  `,
})
export class HandbookAccordionBlock {
  readonly items = input.required<readonly HandbookAccordionItem[]>();
  readonly heading = input<string>('');
  readonly customIcon = input<UiIconName | null>(null);

  protected readonly openSet = signal<ReadonlySet<number>>(new Set([0]));

  protected toggle(idx: number): void {
    this.openSet.update((prev) => {
      const next = new Set(prev);
      if (next.has(idx)) next.delete(idx);
      else next.add(idx);
      return next;
    });
  }

  protected itemIcon(raw?: string | null): UiIconName {
    return (raw as UiIconName) || 'lightbulb';
  }
}
