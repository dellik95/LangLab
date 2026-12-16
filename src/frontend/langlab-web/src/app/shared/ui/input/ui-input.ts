import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiTextControl } from '../field/ui-form-control';
import { Component, input } from '@angular/core';
import { UiIcon, UiIconName } from '../icon/ui-icon';
import type { NumberBounds } from './number-input';

function inputBound(value: unknown): string | undefined {
  return value == null ? undefined : String(value);
}

export type UiInputType = 'text' | 'search' | 'email' | 'password' | 'number' | 'url' | 'time' | 'date';

@Component({
  selector: 'll-input',
  imports: [UiIcon, TranslatePipe],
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
        #nativeControl
        [attr.id]="id()"
        [type]="type()"
        [value]="value()"
        [placeholder]="placeholder()"
        [disabled]="disabled()"
        [readOnly]="readonly()"
        [attr.aria-label]="ariaLabel()"
        [attr.aria-describedby]="describedBy()"
        [attr.aria-invalid]="isInvalid() || null"
        [required]="isRequired()"
        [attr.min]="bounds()?.min ?? min()"
        [attr.max]="bounds()?.max ?? max()"
        [attr.step]="step()"
        [attr.autocomplete]="autocomplete()"
        class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] text-[var(--color-text-primary)] placeholder:text-[var(--color-text-muted)] shadow-2xs transition-all hover:border-[var(--color-primary)]/50 focus:outline-none focus:border-[var(--color-primary)] focus:ring-2 focus:ring-[var(--color-primary)]/25 disabled:cursor-not-allowed disabled:opacity-55 read-only:opacity-65"
        [class]="
          (size() === 'sm' ? 'py-1.5 text-xs min-h-[34px] ' : 'py-2 text-sm min-h-[40px] ') +
          (icon() ? 'pl-9 ' : 'pl-3.5 ') +
          (clearable() && value() ? 'pr-8 ' : 'pr-3.5 ') +
          (monospace() ? 'font-mono' : '')
        "
        (compositionstart)="onCompositionStart()"
        (compositionend)="onCompositionEnd($event)"
        (input)="onInput($event)"
      />
      @if (clearable() && value() && !disabled() && !readonly()) {
        <button
          type="button"
          class="absolute right-2.5 inline-flex h-6 w-6 items-center justify-center rounded-md text-[var(--color-text-muted)] hover:bg-[var(--color-surface-canvas)] hover:text-[var(--color-text-primary)] cursor-pointer"
          [attr.aria-label]="'common.clearField' | t"
          (click)="clear()"
        >
          <ll-icon name="x" [size]="13" />
        </button>
      }
    </div>
  `,
})
export class UiInput extends UiTextControl {
  readonly type = input<UiInputType>('text');
  readonly placeholder = input<string>('');
  readonly icon = input<UiIconName | null>(null);
  readonly size = input<'sm' | 'md'>('md');
  readonly clearable = input<boolean>(false);
  readonly monospace = input<boolean>(false);
  readonly bounds = input<NumberBounds>();
  readonly min = input<string | undefined, unknown>(undefined, { transform: inputBound });
  readonly max = input<string | undefined, unknown>(undefined, { transform: inputBound });
  readonly step = input<string | number | null>(null);
  readonly autocomplete = input<string | null>(null);

  protected clear(): void {
    this.focus();
    this.value.set('');
  }
}
