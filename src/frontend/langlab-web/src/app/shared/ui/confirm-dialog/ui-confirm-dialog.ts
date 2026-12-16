import { UiModal } from './ui-modal';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { Component, input, output } from '@angular/core';
import { UiButton } from '../button/ui-button';

@Component({
  selector: 'll-confirm-dialog',
  imports: [UiModal, TranslatePipe, UiButton],
  templateUrl: './ui-confirm-dialog.html',
})
export class UiConfirmDialog {
  readonly open = input(false);
  readonly title = input.required<string>();
  readonly message = input.required<string>();
  readonly confirmLabel = input('');
  readonly cancelLabel = input('');
  readonly destructive = input(false);
  readonly loading = input(false);

  readonly confirmed = output<void>();
  readonly cancelled = output<void>();

  private static sequence = 0;
  protected readonly titleId = 'll-confirm-title-' + ++UiConfirmDialog.sequence;
}
