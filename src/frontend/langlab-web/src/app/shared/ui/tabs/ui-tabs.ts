import { Component, input, model } from '@angular/core';
import { UiBadge } from '../badge/ui-badge';
import { UiIcon, UiIconName } from '../icon/ui-icon';

export interface UiTabItem {
  readonly id: string;
  readonly label: string;
  readonly icon?: string;
  readonly iconName?: UiIconName;
  readonly badge?: number | string | null;
}

@Component({
  selector: 'll-tabs',
  host: { class: 'block' },
  imports: [UiBadge, UiIcon],
  template: `
    <div
      class="flex flex-wrap items-center gap-x-4 sm:gap-x-5 gap-y-1 border-b border-[var(--color-border)] text-xs sm:text-sm font-bold"
      role="tablist"
      [attr.aria-label]="ariaLabel()"
    >
      @for (tab of items(); track tab.id) {
        <button
          type="button"
          role="tab"
          [attr.aria-selected]="activeId() === tab.id"
          (click)="activeId.set(tab.id)"
          class="pb-2.5 pt-1 -mb-px border-b-2 transition-colors flex items-center gap-1.5 whitespace-nowrap cursor-pointer"
          [class.border-[var(--color-primary)]]="activeId() === tab.id"
          [class.text-[var(--color-primary-on-soft)]]="activeId() === tab.id"
          [class.border-transparent]="activeId() !== tab.id"
          [class.text-[var(--color-text-secondary)]]="activeId() !== tab.id"
        >
          @if (tab.iconName) {
            <ll-icon [name]="tab.iconName" [size]="15" />
          } @else if (tab.icon) {
            <span aria-hidden="true">{{ tab.icon }}</span>
          }
          <span>{{ tab.label }}</span>
          @if (tab.badge !== undefined && tab.badge !== null && tab.badge !== 0 && tab.badge !== '') {
            <ll-badge tone="primary">{{ tab.badge }}</ll-badge>
          }
        </button>
      }
    </div>
  `,
})
export class UiTabs {
  readonly items = input.required<readonly UiTabItem[]>();
  readonly activeId = model.required<string>();
  readonly ariaLabel = input<string | null>(null);
}
