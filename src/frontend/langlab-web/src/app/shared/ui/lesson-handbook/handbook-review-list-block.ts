import { Component, input } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiCheckbox } from '../checkbox/ui-checkbox';
import { UiIcon } from '../icon/ui-icon';
import { UiInteractiveText } from '../word-popover/ui-interactive-text';
import type { HandbookReviewList } from './handbook.models';

@Component({
  selector: 'll-handbook-review-list-block',
  imports: [TranslatePipe, UiCheckbox, UiIcon, UiInteractiveText],
  host: { class: 'contents' },
  templateUrl: './handbook-review-list-block.html',
})
export class HandbookReviewListBlock extends HandbookPart {
  readonly reviewList = input.required<HandbookReviewList>();
  readonly listIndex = input(0);
  readonly variant = input<'two-column' | 'single-column'>('two-column');
  readonly showAudio = input(true);
  readonly interactiveWords = input(true);

  protected isChecklistItemDone(key: string): boolean {
    return this.state().checklistDone.includes(key);
  }

  protected toggleChecklistItem(key: string): void {
    this.updateState(
      (prev) => {
        const exists = prev.checklistDone.includes(key);
        const checklistDone = exists
          ? prev.checklistDone.filter((k) => k !== key)
          : [...prev.checklistDone, key];
        return { ...prev, checklistDone };
      },
      'handbook-review',
    );
  }
}
