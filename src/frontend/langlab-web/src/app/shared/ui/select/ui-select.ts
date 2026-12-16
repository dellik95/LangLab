import { UiFormControl } from '../field/ui-form-control';
import type { FormValueControl } from '@angular/forms/signals';
import { afterRenderEffect, Component, computed, ElementRef, inject, input, linkedSignal, model, signal } from '@angular/core';
import { UiIcon, UiIconName } from '../icon/ui-icon';

export interface UiSelectOption {
  readonly value: string;
  readonly label: string;
  readonly description?: string;
  readonly badge?: string;
  readonly disabled?: boolean;
}

@Component({
  selector: 'll-select',
  imports: [UiIcon],
  host: {
    class: 'relative block w-full',
    '(document:click)': 'onDocumentClick($event)',
    '(keydown.escape)': 'escape($event)',
  },
  template: `
    <button
      type="button"
      #nativeControl
      [attr.id]="id()"
      [disabled]="disabled()"
      role="combobox"
      aria-haspopup="listbox"
      [attr.aria-expanded]="isOpen()"
      [attr.aria-activedescendant]="activeOptionId()"
      [attr.aria-controls]="isOpen() ? listboxId() : null"
      [attr.aria-label]="ariaLabel()"
      [attr.aria-describedby]="describedBy()"
      [attr.aria-invalid]="isInvalid() || missingOption() || null"
      [attr.aria-required]="isRequired() || null"
      [attr.aria-readonly]="readonly() || null"
      class="flex w-full items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] text-left font-medium text-[var(--color-text-primary)] shadow-2xs transition-all hover:border-[var(--color-primary)]/60 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-primary)]/30 focus-visible:border-[var(--color-primary)] disabled:cursor-not-allowed disabled:opacity-55 cursor-pointer"
      [class]="size() === 'sm' ? 'px-3 py-1.5 text-xs min-h-[34px]' : 'px-3.5 py-2 text-sm min-h-[40px]'"
      (click)="toggle($event)"
      (keydown)="onTriggerKeydown($event)"
    >
      <span class="flex items-center gap-2 min-w-0 truncate">
        @if (icon(); as ic) {
          <ll-icon [name]="ic" [size]="size() === 'sm' ? 14 : 16" class="text-[var(--color-text-muted)]" />
        }
        @if (selectedOption(); as opt) {
          <span class="truncate">{{ opt.label }}</span>
          @if (opt.badge) {
            <span class="shrink-0 rounded-md bg-[var(--color-primary-soft)] px-1.5 py-0.5 text-[10px] font-bold uppercase text-[var(--color-primary)]">
              {{ opt.badge }}
            </span>
          }
        } @else {
          <span class="truncate text-[var(--color-text-muted)]">{{ missingOption() ? value() : placeholder() || '—' }}</span>
        }
      </span>

      <ll-icon
        name="chevron-down"
        [size]="size() === 'sm' ? 14 : 16"
        class="text-[var(--color-text-muted)] transition-transform duration-150"
        [class.rotate-180]="isOpen()"
      />
    </button>

    @if (isOpen()) {
      <div
        [id]="listboxId()"
        role="listbox"
        class="absolute left-0 right-0 z-50 mt-1.5 max-h-64 overflow-y-auto rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-1.5 shadow-xl"
      >
        @for (opt of options(); track opt.value) {
          <button
            type="button"
            role="option"
            [id]="optionId($index)"
            tabindex="-1"
            (mousedown)="$event.preventDefault()"
            [class.ring-2]="activeIndex() === $index"
            [class.ring-inset]="activeIndex() === $index"
            [disabled]="opt.disabled"
            [attr.aria-selected]="opt.value === value()"
            class="flex w-full items-center justify-between gap-2 rounded-lg px-2.5 py-2 text-left text-sm transition-colors disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
            [class]="
              opt.value === value()
                ? 'bg-[var(--color-primary-soft)] text-[var(--color-primary)] font-semibold'
                : 'text-[var(--color-text-primary)] hover:bg-[var(--color-surface-canvas)]'
            "
            (click)="selectOption(opt, $event)"
          >
            <span class="min-w-0 flex-1">
              <span class="flex items-center gap-2">
                <span class="truncate">{{ opt.label }}</span>
                @if (opt.badge) {
                  <span class="shrink-0 rounded-md border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-1.5 py-0.5 text-[10px] font-semibold uppercase text-[var(--color-text-secondary)]">
                    {{ opt.badge }}
                  </span>
                }
              </span>
              @if (opt.description) {
                <span class="block text-xs text-[var(--color-text-secondary)] truncate mt-0.5">
                  {{ opt.description }}
                </span>
              }
            </span>
            @if (opt.value === value()) {
              <ll-icon name="check" [size]="15" class="text-[var(--color-primary)]" />
            }
          </button>
        }
      </div>
    }
  `,
})
export class UiSelect extends UiFormControl implements FormValueControl<string> {
  private static nextId = 0;
  private readonly hostRef = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly options = input.required<readonly UiSelectOption[]>();
  readonly value = model<string>('');
  readonly placeholder = input<string>('');
  readonly size = input<'sm' | 'md'>('md');
  readonly icon = input<UiIconName | null>(null);

  private readonly expanded = signal(false);
  protected readonly isOpen = computed(() => this.expanded() && !this.disabled() && !this.readonly());
  protected readonly listboxId = signal(`ll-select-listbox-${++UiSelect.nextId}`);
  protected readonly selectedOption = computed(() =>
    this.options().find(option => option.value === this.value()) ?? null,
  );
  // A refresh may temporarily omit a saved value. Never change the caller's model on a read.
  protected readonly missingOption = computed(() => !!this.value() && !this.selectedOption());
  protected readonly activeIndex = linkedSignal(() => {
    if (!this.isOpen()) return -1;
    const selected = this.options().findIndex(option => option.value === this.value() && !option.disabled);
    return selected >= 0 ? selected : this.options().findIndex(option => !option.disabled);
  });
  protected readonly activeOptionId = computed(() =>
    this.isOpen() && this.activeIndex() >= 0 ? this.optionId(this.activeIndex()) : null);

  constructor() {
    super();
    afterRenderEffect(() => {
      const id = this.activeOptionId();
      if (id) this.hostRef.nativeElement.querySelector<HTMLElement>('#' + id)?.scrollIntoView?.({ block: 'nearest' });
    });
  }

  protected optionId(index: number): string {
    return this.listboxId() + '-option-' + index;
  }

  protected toggle(event: MouseEvent): void {
    event.stopPropagation();
    if (this.disabled() || this.readonly()) return;
    this.expanded.update(open => !open);
  }

  protected escape(event: Event): void {
    if (!this.isOpen()) return;
    event.preventDefault();
    event.stopPropagation();
    this.close();
    this.focus();
  }

  protected close(): void {
    this.expanded.set(false);
  }

  protected selectOption(option: UiSelectOption, event: Event): void {
    event.stopPropagation();
    if (option.disabled || this.disabled() || this.readonly()) return;
    this.value.set(option.value);
    this.focus();
    this.close();
  }

  protected onTriggerKeydown(event: KeyboardEvent): void {
    if (this.disabled() || this.readonly() || event.isComposing) return;
    if (event.key === 'Tab') {
      this.close();
      return;
    }
    const options = this.options();
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      if (!this.isOpen()) this.expanded.set(true);
      else {
        const active = options[this.activeIndex()];
        if (active) this.selectOption(active, event);
      }
      return;
    }
    if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) return;
    event.preventDefault();
    const enabled = options.map((_, index) => index).filter(index => !options[index].disabled);
    if (!enabled.length) return;
    const open = this.isOpen();
    this.expanded.set(true);
    const current = enabled.indexOf(this.activeIndex());
    const last = enabled.length - 1;
    if (event.key === 'Home') this.activeIndex.set(enabled[0]);
    else if (event.key === 'End') this.activeIndex.set(enabled[last]);
    else if (!open && !this.selectedOption()) this.activeIndex.set(enabled[event.key === 'ArrowUp' ? last : 0]);
    else {
      const delta = event.key === 'ArrowDown' ? 1 : -1;
      this.activeIndex.set(enabled[(current + delta + enabled.length) % enabled.length]);
    }
  }

  protected override onFocusOut(event: FocusEvent): void {
    if (!this.hostRef.nativeElement.contains(event.relatedTarget as Node | null)) this.close();
    super.onFocusOut(event);
  }

  protected onDocumentClick(event: MouseEvent): void {
    if (this.isOpen() && !this.hostRef.nativeElement.contains(event.target as Node)) this.close();
  }
}
