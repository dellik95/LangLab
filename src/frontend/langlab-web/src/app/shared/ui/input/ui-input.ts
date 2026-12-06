import { Component, input, model } from '@angular/core';
import { UiIcon, UiIconName } from '../icon/ui-icon';

export type UiInputType = 'text' | 'search' | 'email' | 'password' | 'number' | 'url' | 'time';

@Component({
  selector: 'll-input',
  imports: [UiIcon],
  host: { class: 'block w-full' },
  template: `
    <div class="relative flex items-center w-full">
      @if (icon(); as ic) {
        <ll-icon
          [name]="ic"
          [size]="size() === 'sm' ? 14 : 16"
          class="pointer-events-none absolute left-3 text-[var(--color-text-muted)]"
        />
      }
      <input
        [id]="inputId() || null"
        [type]="type()"
        [value]="value()"
        [placeholder]="placeholder()"
        [disabled]="disabled()"
        [readOnly]="readonly()"
        [attr.aria-label]="ariaLabel()"
        [attr.min]="min()"
        [attr.max]="max()"
        [attr.step]="step()"
        [attr.autocomplete]="autocomplete()"
        class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] text-[var(--color-text-primary)] placeholder:text-[var(--color-text-muted)] shadow-2xs transition-all hover:border-[var(--color-primary)]/50 focus:outline-none focus:border-[var(--color-primary)] focus:ring-2 focus:ring-[var(--color-primary)]/25 disabled:cursor-not-allowed disabled:opacity-55 read-only:opacity-65"
        [class]="
          (size() === 'sm' ? 'py-1.5 text-xs min-h-[34px] ' : 'py-2 text-sm min-h-[40px] ') +
          (icon() ? 'pl-9 ' : 'pl-3.5 ') +
          (clearable() && value() ? 'pr-8 ' : 'pr-3.5 ') +
          (monospace() ? 'font-mono' : '')
        "
        (input)="onInput($event)"
      />
      @if (clearable() && value() && !disabled() && !readonly()) {
        <button
          type="button"
          class="absolute right-2.5 inline-flex h-5 w-5 items-center justify-center rounded-md text-[var(--color-text-muted)] hover:bg-[var(--color-surface-canvas)] hover:text-[var(--color-text-primary)] cursor-pointer"
          aria-label="Clear"
          (click)="value.set('')"
        >
          <ll-icon name="x" [size]="13" />
        </button>
      }
    </div>
  `,
})
export class UiInput {
  readonly value = model<string>('');
  readonly type = input<UiInputType>('text');
  readonly placeholder = input<string>('');
  readonly disabled = input<boolean>(false);
  readonly readonly = input<boolean>(false);
  readonly inputId = input<string>('');
  readonly ariaLabel = input<string | null>(null);
  readonly icon = input<UiIconName | null>(null);
  readonly size = input<'sm' | 'md'>('md');
  readonly clearable = input<boolean>(false);
  readonly monospace = input<boolean>(false);
  readonly min = input<string | number | null>(null);
  readonly max = input<string | number | null>(null);
  readonly step = input<string | number | null>(null);
  readonly autocomplete = input<string | null>(null);

  protected onInput(event: Event): void {
    const el = event.target as HTMLInputElement;
    this.value.set(el.value);
  }
}
