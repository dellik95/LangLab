import { DOCUMENT } from '@angular/common';
import { A11yModule } from '@angular/cdk/a11y';
import { Component, ElementRef, inject, input, output } from '@angular/core';

@Component({
  selector: 'll-modal',
  imports: [A11yModule],
  host: { '(document:keydown.escape)': 'escape($event)' },
  template: `
    <div class="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-3"
         (click)="dismiss()">
      <div role="dialog" aria-modal="true" [attr.aria-labelledby]="labelledBy()"
           cdkTrapFocus cdkTrapFocusAutoCapture
           [class.max-w-xl]="wide()" [class.max-w-md]="!wide()"
           class="w-full max-h-[calc(100dvh-1.5rem)] overflow-y-auto overscroll-contain rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 sm:p-6 shadow-xl space-y-4"
           (click)="$event.stopPropagation()">
        <ng-content />
      </div>
    </div>
  `,
})
export class UiModal {
  private readonly document = inject(DOCUMENT);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  readonly labelledBy = input.required<string>();
  readonly busy = input(false);
  readonly wide = input(false);
  readonly dismissed = output<void>();

  protected dismiss(): void {
    if (!this.busy()) this.dismissed.emit();
  }

  protected escape(event: Event): void {
    const dialogs = this.document.querySelectorAll('ll-modal [aria-modal="true"]');
    if (event.defaultPrevented || !this.host.nativeElement.contains(dialogs[dialogs.length - 1])) return;
    event.preventDefault();
    this.dismiss();
  }
}
