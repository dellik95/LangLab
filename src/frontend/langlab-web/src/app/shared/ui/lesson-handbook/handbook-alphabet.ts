import { Component, computed, input, signal } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon } from '../icon/ui-icon';
import { UiInteractiveText } from '../word-popover/ui-interactive-text';
import { UiRichText } from '../rich-text/ui-rich-text';
import type { HandbookAlphabetLetter } from './handbook.models';

@Component({
  selector: 'll-handbook-alphabet',
  imports: [TranslatePipe, UiIcon, UiInteractiveText, UiRichText],
  host: { class: 'contents' },
  templateUrl: './handbook-alphabet.html',
})
export class HandbookAlphabet extends HandbookPart {
  readonly letters = input.required<readonly HandbookAlphabetLetter[]>();
  readonly variant = input<'grid' | 'compact'>('grid');
  readonly showAudio = input(true);
  readonly interactiveWords = input(true);

  protected readonly selectedLetterIndex = signal(0);
  protected readonly selectedLetter = computed(
    () => this.letters()[this.selectedLetterIndex()] ?? this.letters()[0] ?? null,
  );
}
