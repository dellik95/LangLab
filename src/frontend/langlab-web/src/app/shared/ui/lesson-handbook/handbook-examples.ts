import { Component, computed, input, signal } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon } from '../icon/ui-icon';
import { UiInteractiveText } from '../word-popover/ui-interactive-text';
import type { HandbookExample } from './handbook.models';

@Component({
  selector: 'll-handbook-examples',
  imports: [TranslatePipe, UiIcon, UiInteractiveText],
  host: { class: 'contents' },
  templateUrl: './handbook-examples.html',
})
export class HandbookExamples extends HandbookPart {
  readonly examples = input.required<readonly HandbookExample[]>();
  readonly sectionId = input.required<string>();
  readonly variant = input<'grid-2' | 'grid-3' | 'list' | 'compact-chips'>('grid-2');
  readonly showPhoneticsOverride = input<boolean | undefined>(undefined);
  readonly showTranslations = input(true);
  readonly revealTranslationsOnClick = input(false);
  readonly showAudio = input(true);
  readonly interactiveWords = input(true);

  private readonly revealedSet = signal<ReadonlySet<number>>(new Set());

  protected readonly effectivePhonetics = computed(
    () => this.showPhoneticsOverride() ?? this.showPhonetics(),
  );

  protected readonly containerClass = computed(() => {
    switch (this.variant()) {
      case 'grid-3':
        return 'grid gap-2.5 sm:grid-cols-2 lg:grid-cols-3';
      case 'list':
        return 'flex flex-col gap-2';
      case 'compact-chips':
        return 'flex flex-wrap gap-2';
      default:
        return 'grid gap-2.5 sm:grid-cols-2';
    }
  });

  protected isTranslationVisible(idx: number): boolean {
    if (!this.showTranslations()) return false;
    if (!this.revealTranslationsOnClick()) return true;
    return this.revealedSet().has(idx);
  }

  protected toggleReveal(idx: number): void {
    this.revealedSet.update((prev) => {
      const next = new Set(prev);
      if (next.has(idx)) next.delete(idx);
      else next.add(idx);
      return next;
    });
  }
}
