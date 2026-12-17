import {
  booleanAttribute, computed, Directive, ElementRef, inject, input, model, output, viewChild,
} from '@angular/core';
import type { FormValueControl } from '@angular/forms/signals';
import { UiField } from './ui-field';

@Directive({ host: { '(focusout)': 'onFocusOut($event)' } })
export abstract class UiFormControl {
  private readonly field = inject(UiField, { optional: true });
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly nativeControl = viewChild.required<ElementRef<HTMLElement>>('nativeControl');

  readonly inputId = input('');
  readonly ariaLabel = input<string | null>(null);
  readonly ariaDescribedBy = input<string | null>(null);
  readonly required = input(false, { transform: booleanAttribute });
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly readonly = input(false, { transform: booleanAttribute });
  readonly invalid = input(false, { transform: booleanAttribute });
  readonly touch = output<void>();

  protected readonly id = computed(() => this.inputId() || this.field?.fieldId() || null);
  protected readonly isRequired = computed(() => this.required() || !!this.field?.required());
  protected readonly isInvalid = computed(() => this.invalid() || !!this.field?.errorMessage());
  protected readonly describedBy = computed(() => {
    const ids = [this.ariaDescribedBy(), this.field?.descriptionId()].filter(Boolean);
    return ids.length ? [...new Set(ids)].join(' ') : null;
  });

  focus(options?: FocusOptions): void {
    this.nativeControl().nativeElement.focus(options);
  }

  protected onFocusOut(event: FocusEvent): void {
    if (this.host.nativeElement.contains(event.relatedTarget as Node | null)) return;
    this.touch.emit();
  }
}

@Directive()
export abstract class UiTextControl extends UiFormControl implements FormValueControl<string> {
  readonly value = model('');
  private composing = false;

  protected onCompositionStart(): void {
    this.composing = true;
  }

  protected onCompositionEnd(event: CompositionEvent): void {
    this.composing = false;
    this.onInput(event);
  }

  protected onInput(event: Event): void {
    if (this.composing || this.disabled() || this.readonly()) return;
    this.value.set((event.target as HTMLInputElement | HTMLTextAreaElement).value);
  }
}
