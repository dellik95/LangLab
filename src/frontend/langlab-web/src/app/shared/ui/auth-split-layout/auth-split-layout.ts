import { Component, input } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiCard } from '../card/ui-card';
import { TargetText } from '../target-text/target-text';

@Component({
  selector: 'll-auth-split-layout',
  imports: [TranslatePipe, UiCard, TargetText],
  templateUrl: './auth-split-layout.html',
})
export class AuthSplitLayout {
  readonly title = input.required<string>();
  readonly subtitle = input<string | null>(null);
}
