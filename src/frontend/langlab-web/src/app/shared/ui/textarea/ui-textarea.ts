import { Component, input, model } from '@angular/core';

@Component({
  selector: 'll-textarea',
  host: { class: 'block w-full' },
  template: `
    <textarea
      [id]="inputId() || null"
      [rows]="rows()"
      [value]="value()"
      [placeholder]="placeholder()"
      [disabled]="disabled()"
      [readOnly]="readonly()"
      [attr.aria-label]="ariaLabel()"
      class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2.5 text-sm text-[var(--color-text-primary)] placeholder:text-[var(--color-text-muted)] shadow-2xs transition-all hover:border-[var(--color-primary)]/50 focus:outline-none focus:border-[var(--color-primary)] focus:ring-2 focus:ring-[var(--color-primary)]/25 disabled:cursor-not-allowed disabled:opacity-55 read-only:opacity-65"
      [class.font-mono]="monospace()"
      [class.text-xs]="monospace()"
      (input)="onInput($event)"
    ></textarea>
  `,
})
export class UiTextarea {
  readonly value = model<string>('');
  readonly rows = input<number>(3);
  readonly placeholder = input<string>('');
  readonly disabled = input<boolean>(false);
  readonly readonly = input<boolean>(false);
  readonly inputId = input<string>('');
  readonly ariaLabel = input<string | null>(null);
  readonly monospace = input<boolean>(false);

  protected onInput(event: Event): void {
    const el = event.target as HTMLTextAreaElement;
    this.value.set(el.value);
  }
}
