import { Component, input } from '@angular/core';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiCard } from '../../shared/ui';

@Component({
  selector: 'll-legal-page',
  imports: [TranslatePipe, UiCard],
  templateUrl: './legal-page.html',
})
export class LegalPage {
  readonly documentType = input<'privacy' | 'terms'>('privacy');
}
