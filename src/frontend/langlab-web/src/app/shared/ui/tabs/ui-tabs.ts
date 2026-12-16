import { Component, computed, effect, input, model } from '@angular/core';
import { UiBadge } from '../badge/ui-badge';
import { UiIcon, UiIconName } from '../icon/ui-icon';

export interface UiTabItem {
  readonly id: string;
  readonly label: string;
  readonly disabled?: boolean;
  readonly icon?: string;
  readonly iconName?: UiIconName;
  readonly badge?: number | string | null;
}

@Component({
  selector: 'll-tabs',
  host: { class: 'block min-w-0 space-y-4' },
  imports: [UiBadge, UiIcon],
  template: `
    <div
      class="flex flex-wrap items-center gap-x-4 sm:gap-x-5 gap-y-1 border-b border-[var(--color-border)] text-xs sm:text-sm font-bold"
      role="tablist"
      [class.justify-center]="centered()"
      (keydown)="navigate($event)"
      [attr.aria-label]="ariaLabel()"
    >
      @for (tab of items(); track tab.id) {
        <button
          type="button"
          role="tab"
          [attr.aria-selected]="selected() === tab.id"
          [id]="tabId(tab.id)"
          [attr.aria-controls]="panelId(tab.id)"
          [attr.tabindex]="selected() === tab.id ? 0 : -1"
          [disabled]="tab.disabled ?? false"
          (click)="activeId.set(tab.id)"
          class="disabled:opacity-50 disabled:cursor-not-allowed focus-visible:outline-2 focus-visible:outline-offset-2 pb-2.5 pt-1 -mb-px border-b-2 transition-colors flex items-center gap-1.5 whitespace-nowrap cursor-pointer"
          [class.border-[var(--color-primary)]]="selected() === tab.id"
          [class.text-[var(--color-primary-on-soft)]]="selected() === tab.id"
          [class.border-transparent]="selected() !== tab.id"
          [class.text-[var(--color-text-secondary)]]="selected() !== tab.id"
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
    @for (tab of items(); track tab.id) {
      @if (tab.id !== selected()) {
        <div role="tabpanel" hidden [id]="panelId(tab.id)" [attr.aria-labelledby]="tabId(tab.id)"></div>
      }
    }
    @if (selected(); as id) {
      <div role="tabpanel" tabindex="0" [id]="panelId(id)" [attr.aria-labelledby]="tabId(id)" class="min-w-0 space-y-4">
        <ng-content />
      </div>
    }
  `,
})
export class UiTabs {
  private static sequence = 0;
  private readonly prefix = 'll-tabs-' + ++UiTabs.sequence;
  readonly centered = input(false);
  readonly items = input.required<readonly UiTabItem[]>();
  readonly activeId = model.required<string>();
  readonly ariaLabel = input<string | null>(null);
  private readonly enabled = computed(() => this.items().filter(item => !item.disabled));
  protected readonly selected = computed(() => {
    const available = this.enabled();
    return available.some(item => item.id === this.activeId()) ? this.activeId() : available[0]?.id;
  });

  constructor() {
    effect(() => {
      const id = this.selected();
      if (id && id !== this.activeId()) this.activeId.set(id);
    });
  }

  protected tabId(id: string): string { return this.prefix + '-tab-' + id; }
  protected panelId(id: string): string { return this.prefix + '-panel-' + id; }

  protected navigate(event: KeyboardEvent): void {
    if (event.altKey || event.ctrlKey || event.metaKey || event.isComposing) return;
    const tabs = this.enabled();
    if (!tabs.length) return;
    const current = tabs.findIndex(tab => tab.id === this.selected());
    let index: number;
    switch (event.key) {
      case 'Home': index = 0; break;
      case 'End': index = tabs.length - 1; break;
      case 'ArrowLeft': index = (current + tabs.length - 1) % tabs.length; break;
      case 'ArrowRight': index = (current + 1) % tabs.length; break;
      default: return;
    }
    event.preventDefault();
    const id = tabs[index].id;
    this.activeId.set(id);
    (event.currentTarget as HTMLElement).ownerDocument.getElementById(this.tabId(id))?.focus();
  }
}
