import { UiFormControl } from '../field/ui-form-control';
import type { FormCheckboxControl } from '@angular/forms/signals';
import { Component, input, model } from '@angular/core';
import { UiIcon } from '../icon/ui-icon';

export type CheckboxVariant = 'checkbox' | 'switch';
export type CheckboxTone = 'primary' | 'danger';
export type CheckboxSize = 'sm' | 'md';

@Component({
  selector: 'll-checkbox',
  imports: [UiIcon],
  host: { class: 'inline-flex max-w-full' },
  template: `
    <label
      class="group inline-flex w-full select-none items-start gap-2.5"
      [class]="
        (disabled() ? 'cursor-not-allowed opacity-55 ' : 'cursor-pointer ') +
        (layout() === 'between' ? 'justify-between flex-row-reverse ' : '')
      "
    >
      <span class="relative inline-flex shrink-0 items-center justify-center" [class]="variant() === 'switch' ? 'mt-0.5' : 'mt-0.5'">
        <input
          #nativeControl
          [attr.id]="id()"
          type="checkbox"
          class="peer sr-only"
          [checked]="checked()"
          [disabled]="disabled()"
          [attr.aria-label]="ariaLabel()"
          [attr.aria-describedby]="describedBy()"
          [attr.aria-invalid]="isInvalid() || null"
          [required]="isRequired()"
          [attr.aria-readonly]="readonly() || null"
          (click)="onClick($event)"
          (change)="onNativeChange($event)"
        />

        @if (variant() === 'switch') {
          <span
            aria-hidden="true"
            class="relative inline-flex shrink-0 items-center rounded-full border transition-all duration-200 peer-focus-visible:ring-2 peer-focus-visible:ring-[var(--color-primary)]/40 peer-focus-visible:ring-offset-2 peer-focus-visible:ring-offset-[var(--color-surface-card)]"
            [class]="
              (size() === 'sm' ? 'h-5 w-9 ' : 'h-6 w-11 ') +
              (checked()
                ? tone() === 'danger'
                  ? 'border-[var(--color-danger)] bg-[var(--color-danger-solid)]'
                  : 'border-[var(--color-primary)] bg-[var(--color-primary)]'
                : 'border-[var(--color-border)] bg-[var(--color-surface-subtle)] group-hover:border-[var(--color-primary)]/60')
            "
          >
            <span
              class="inline-block rounded-full bg-white shadow-xs transition-transform duration-200"
              [class]="
                (size() === 'sm' ? 'h-3.5 w-3.5 ' : 'h-4 w-4 ') +
                (checked()
                  ? size() === 'sm'
                    ? 'translate-x-[18px]'
                    : 'translate-x-[22px]'
                  : 'translate-x-0.5')
              "
            ></span>
          </span>
        } @else {
          <span
            aria-hidden="true"
            class="inline-flex shrink-0 items-center justify-center rounded-lg border-2 transition-all duration-150 peer-focus-visible:ring-2 peer-focus-visible:ring-[var(--color-primary)]/40 peer-focus-visible:ring-offset-2 peer-focus-visible:ring-offset-[var(--color-surface-card)]"
            [class]="
              (size() === 'sm' ? 'h-4 w-4 rounded-md ' : 'h-5 w-5 rounded-lg ') +
              (checked()
                ? tone() === 'danger'
                  ? 'border-[var(--color-danger)] bg-[var(--color-danger-solid)] text-white shadow-xs'
                  : 'border-[var(--color-primary)] bg-[var(--color-primary)] text-white shadow-xs'
                : invalid()
                  ? 'border-[var(--color-danger)] bg-[var(--color-surface-card)] text-transparent'
                  : 'border-[var(--color-border-strong,var(--color-border))] bg-[var(--color-surface-card)] text-transparent group-hover:border-[var(--color-primary)] group-hover:bg-[var(--color-primary-soft)]/35')
            "
          >
            <ll-icon
              name="check"
              [size]="size() === 'sm' ? 11 : 13"
              [strokeWidth]="3"
              [class]="checked() ? 'scale-100 opacity-100 transition-all duration-150' : 'scale-75 opacity-0 transition-all duration-150'"
            />
          </span>
        }
      </span>

      @if (label() || description()) {
        <span class="flex-1 space-y-0.5 leading-snug">
          @if (label()) {
            <span
              class="block font-semibold text-[var(--color-text-primary)]"
              [class]="size() === 'sm' ? 'text-xs' : 'text-xs sm:text-sm'"
            >
              {{ label() }}
            </span>
          }
          @if (description()) {
            <span class="block text-xs text-[var(--color-text-secondary)] leading-relaxed">
              {{ description() }}
            </span>
          }
        </span>
      } @else {
        <span class="flex-1 leading-snug text-xs sm:text-sm text-[var(--color-text-primary)]">
          <ng-content />
        </span>
      }
    </label>
  `,
})
export class UiCheckbox extends UiFormControl implements FormCheckboxControl {
  readonly checked = model<boolean>(false);
  readonly variant = input<CheckboxVariant>('checkbox');
  readonly tone = input<CheckboxTone>('primary');
  readonly size = input<CheckboxSize>('md');
  readonly layout = input<'inline' | 'between'>('inline');
  readonly label = input<string>('');
  readonly description = input<string>('');

  protected onClick(event: Event): void {
    if (this.readonly()) event.preventDefault();
  }

  protected onNativeChange(event: Event): void {
    if (this.readonly() || this.disabled()) return;
    const next = (event.target as HTMLInputElement).checked;
    this.checked.set(next);
  }
}
