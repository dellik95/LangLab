import { DOCUMENT } from '@angular/common';
import { A11yModule } from '@angular/cdk/a11y';
import { Component, computed, ElementRef, inject, input, output } from '@angular/core';

export type ModalSize = 'md' | 'lg' | 'xl' | '2xl' | '3xl';

const MODAL_SIZE_CLASS: Record<ModalSize, string> = {
  md: 'max-w-md',
  lg: 'max-w-xl',
  xl: 'max-w-2xl',
  '2xl': 'max-w-3xl',
  '3xl': 'max-w-4xl',
};

@Component({
  selector: 'll-modal',
  imports: [A11yModule],
  host: { '(document:keydown.escape)': 'escape($event)' },
  template: `
    <div class="fixed inset-0 z-50 flex items-center justify-center bg-black/55 backdrop-blur-xs p-3 sm:p-5"
         (click)="dismiss()">
      <div role="dialog" aria-modal="true" [attr.aria-labelledby]="labelledBy()"
           cdkTrapFocus cdkTrapFocusAutoCapture
           [class]="dialogClass()"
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
  readonly size = input<ModalSize | null>(null);
  readonly dismissed = output<void>();

  protected readonly dialogClass = computed(() => {
    const resolved: ModalSize = this.size() ?? (this.wide() ? 'lg' : 'md');
    return `w-full ${MODAL_SIZE_CLASS[resolved]} max-h-[calc(100dvh-1.5rem)] sm:max-h-[calc(100dvh-2.5rem)] overflow-y-auto overscroll-contain rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 sm:p-6 shadow-2xl space-y-4`;
  });

  protected dismiss(): void {
    if (!this.busy()) this.dismissed.emit();
  }

  protected escape(event: Event): void {
    const dialogs = this.document.querySelectorAll('ll-modal [aria-modal="true"]');
    if (event.defaultPrevented || dialogs[dialogs.length - 1]?.closest('ll-modal') !== this.host.nativeElement) return;
    event.preventDefault();
    this.dismiss();
  }
}
