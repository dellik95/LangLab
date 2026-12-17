import { Component, computed, Directive, inject, input } from '@angular/core';

@Component({
  selector: 'll-field',
  template: `
    <div class="space-y-1.5">
      <label
        [attr.for]="fieldId()"
        class="block text-sm font-medium text-[var(--color-text-primary)]"
      >
        {{ label() }}
        @if (required()) {
          <span aria-hidden="true" class="text-[var(--color-danger)] ml-0.5">*</span>
        }
      </label>

      <ng-content />

      @if (hint() && !hasError()) {
        <p [id]="hintId()" class="text-xs text-[var(--color-text-secondary)]">
          {{ hint() }}
        </p>
      }

      <div
        [id]="errorId()"
        role="status"
        class="min-h-0"
      >
        @if (errorMessage()) {
          <p class="text-xs font-medium text-[var(--color-danger)]">
            {{ errorMessage() }}
          </p>
        }
      </div>
    </div>
  `,
})
export class UiField {
  readonly fieldId = input.required<string>();
  readonly label = input.required<string>();
  readonly required = input(false);
  readonly hint = input<string | null>(null);
  readonly errorMessage = input<string | null>(null);

  protected readonly hasError = computed(() => Boolean(this.errorMessage()));
  protected readonly hintId = computed(() => `${this.fieldId()}-hint`);
  readonly descriptionId = computed(() => this.hasError() ? this.errorId() : this.hint() ? this.hintId() : null);
  protected readonly errorId = computed(() => `${this.fieldId()}-error`);
}

@Directive({
  selector: 'input[llFieldControl]',
  host: {
    '[attr.aria-describedby]': 'field.descriptionId()',
    '[attr.aria-invalid]': 'field.errorMessage() ? true : null',
    '[attr.aria-required]': 'field.required() || null',
  },
})
export class UiFieldControl {
  protected readonly field = inject(UiField);
}
