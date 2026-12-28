import { Component, computed, inject, input, signal } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiButton } from '../button/ui-button';
import { UiInteractiveText } from '../word-popover/ui-interactive-text';
import { UiRichText } from '../rich-text/ui-rich-text';
import type { HandbookPromptExercise } from './handbook.models';
import { checkAnswers } from './handbook-progress';

@Component({
  selector: 'll-handbook-prompts',
  imports: [TranslatePipe, UiButton, UiInteractiveText, UiRichText],
  host: { class: 'contents' },
  templateUrl: './handbook-prompts.html',
})
export class HandbookPrompts extends HandbookPart {
  private readonly languageRegistry = inject(LanguageRegistryStore);
  protected readonly specialChars = computed(
    () => this.languageRegistry.findByCode(this.targetLanguage()).specialChars,
  );
  readonly kind = input.required<'gaps' | 'translations'>();
  readonly items = input.required<readonly HandbookPromptExercise[]>();
  readonly offset = input(0);

  protected readonly active = signal(0);
  protected readonly checked = signal(false);
  protected readonly wrong = signal(new Set<number>());
  protected readonly revealed = signal(new Set<number>());
  protected readonly answers = computed(() =>
    this.kind() === 'gaps' ? this.state().gapInputs : this.state().translationInputs,
  );
  protected readonly solved = computed(() =>
    this.kind() === 'gaps' ? this.state().gapSolved : this.state().translationSolved,
  );
  protected readonly solvedInBlockCount = computed(() => {
    const start = this.offset();
    const end = start + this.items().length;
    return this.solved().filter((i) => i >= start && i < end).length;
  });
  protected readonly canCheck = computed(() =>
    this.items().some((_, i) => !!this.answers()[this.offset() + i]?.trim()),
  );

  protected feedbackId(localIndex: number) {
    return 'feedback-' + this.lessonId() + '-' + this.kind() + '-' + (this.offset() + localIndex);
  }

  protected reveal(localIndex: number) {
    this.revealed.update((current) => new Set(current).add(this.offset() + localIndex));
  }

  protected insert(char: string) {
    const index = this.active();
    this.change(index, (this.answers()[this.offset() + index] ?? '') + char);
  }

  protected change(localIndex: number, value: string) {
    const globalIndex = this.offset() + localIndex;
    this.checked.set(false);
    this.wrong.update((current) => new Set([...current].filter((i) => i !== globalIndex)));
    this.revealed.update((current) => new Set([...current].filter((i) => i !== globalIndex)));
    const gaps = this.kind() === 'gaps';
    const anchor = gaps ? `handbook-gap-${globalIndex}` : `handbook-translation-${globalIndex}`;
    this.updateState(
      (prev) =>
        gaps
          ? {
              ...prev,
              gapInputs: { ...prev.gapInputs, [globalIndex]: value },
              gapSolved: prev.gapSolved.filter((i) => i !== globalIndex),
            }
          : {
              ...prev,
              translationInputs: { ...prev.translationInputs, [globalIndex]: value },
              translationSolved: prev.translationSolved.filter((i) => i !== globalIndex),
            },
      anchor,
    );
  }

  protected check(event?: Event) {
    if ((event instanceof KeyboardEvent && (event.isComposing || event.repeat)) || !this.canCheck())
      return;
    event?.preventDefault();
    const start = this.offset();
    const end = start + this.items().length;
    const { solved, wrong } = checkAnswers(this.items(), this.answers(), start);
    this.wrong.set(new Set(wrong));
    this.checked.set(true);
    const gaps = this.kind() === 'gaps';
    const anchor = gaps ? 'handbook-practice-gaps' : 'handbook-practice-translations';
    this.updateState((prev) => {
      if (gaps) {
        const outside = prev.gapSolved.filter((i) => i < start || i >= end);
        return { ...prev, gapSolved: [...outside, ...solved] };
      }
      const outside = prev.translationSolved.filter((i) => i < start || i >= end);
      return { ...prev, translationSolved: [...outside, ...solved] };
    }, anchor);
  }
}
