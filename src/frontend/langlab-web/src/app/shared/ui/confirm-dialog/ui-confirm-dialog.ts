import { A11yModule } from '@angular/cdk/a11y';
import { Component, computed, input, output } from '@angular/core';
import { UiButton } from '../button/ui-button';

@Component({
  selector: 'll-confirm-dialog',
  imports: [A11yModule, UiButton],
  templateUrl: './ui-confirm-dialog.html',
  host: {
    '(document:keydown.escape)': 'onEscape()',
  },
})
export class UiConfirmDialog {
  readonly open = input(false);
  readonly title = input.required<string>();
  readonly message = input.required<string>();
  readonly confirmLabel = input('Confirm');
  readonly cancelLabel = input('Cancel');
  readonly destructive = input(false);
  readonly loading = input(false);

  readonly confirmed = output<void>();
  readonly cancelled = output<void>();

  protected readonly titleId = computed(
    () => `dialog-title-${this.title().toLowerCase().replace(/[^a-z0-9]+/g, '-')}`,
  );

  protected onEscape(): void {
    if (this.open() && !this.loading()) {
      this.cancelled.emit();
    }
  }
}
