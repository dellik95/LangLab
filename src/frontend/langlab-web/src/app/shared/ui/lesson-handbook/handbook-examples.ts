import { Component, input } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiInteractiveText } from '../word-popover/ui-interactive-text';
import type { HandbookExample } from './handbook.models';

@Component({
  selector: 'll-handbook-examples',
  imports: [TranslatePipe, UiInteractiveText],
  host: { class: 'contents' },
  templateUrl: './handbook-examples.html',
})
export class HandbookExamples extends HandbookPart {
  readonly examples = input.required<readonly HandbookExample[]>();
  readonly sectionId = input.required<string>();
}
