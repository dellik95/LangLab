import { Component, computed, ElementRef, inject, input, model, signal } from '@angular/core';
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
    '(keydown.escape)': 'close()',
  },
  template: `
    <button
      type="button"
      [id]="inputId() || null"
      [disabled]="disabled()"
      role="combobox"
      aria-haspopup="listbox"
      [attr.aria-expanded]="isOpen()"
      [attr.aria-controls]="listboxId()"
      [attr.aria-label]="ariaLabel()"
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
          <span class="truncate text-[var(--color-text-muted)]">{{ placeholder() || '—' }}</span>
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
export class UiSelect {
  private static nextId = 0;
  private readonly hostRef = inject(ElementRef<HTMLElement>);

  readonly options = input.required<readonly UiSelectOption[]>();
  readonly value = model<string>('');
  readonly placeholder = input<string>('');
  readonly disabled = input<boolean>(false);
  readonly inputId = input<string>('');
  readonly ariaLabel = input<string | null>(null);
  readonly size = input<'sm' | 'md'>('md');
  readonly icon = input<UiIconName | null>(null);

  protected readonly isOpen = signal(false);
  protected readonly listboxId = signal(`ll-select-listbox-${++UiSelect.nextId}`);

  protected readonly selectedOption = computed(() =>
    this.options().find((o) => o.value === this.value()) ?? null,
  );

  protected toggle(event: MouseEvent): void {
    event.stopPropagation();
    if (this.disabled()) return;
    this.isOpen.update((v) => !v);
  }

  protected close(): void {
    this.isOpen.set(false);
  }

  protected selectOption(opt: UiSelectOption, event: MouseEvent): void {
    event.stopPropagation();
    if (opt.disabled) return;
    this.value.set(opt.value);
    this.isOpen.set(false);
  }

  protected onTriggerKeydown(event: KeyboardEvent): void {
    if (this.disabled()) return;
    const opts = this.options().filter((o) => !o.disabled);
    if (opts.length === 0) return;

    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      const idx = opts.findIndex((o) => o.value === this.value());
      const nextIdx =
        event.key === 'ArrowDown'
          ? (idx + 1) % opts.length
          : (idx - 1 + opts.length) % opts.length;
      this.value.set(opts[nextIdx].value);
    } else if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.isOpen.update((v) => !v);
    }
  }

  protected onDocumentClick(event: MouseEvent): void {
    if (!this.isOpen()) return;
    if (!this.hostRef.nativeElement.contains(event.target as Node)) {
      this.isOpen.set(false);
    }
  }
}
