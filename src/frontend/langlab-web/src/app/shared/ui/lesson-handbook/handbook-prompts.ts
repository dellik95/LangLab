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
  protected readonly specialChars = computed(() => this.languageRegistry.findByCode(this.targetLanguage()).specialChars);
  readonly kind = input.required<'gaps' | 'translations'>();
  readonly items = input.required<readonly HandbookPromptExercise[]>();
  protected readonly active = signal(0);
  protected readonly checked = signal(false);
  protected readonly wrong = signal(new Set<number>());
  protected readonly revealed = signal(new Set<number>());
  protected readonly answers = computed(() => this.kind() === 'gaps' ? this.state().gapInputs : this.state().translationInputs);
  protected readonly solved = computed(() => this.kind() === 'gaps' ? this.state().gapSolved : this.state().translationSolved);
  protected readonly canCheck = computed(() => this.items().some((_, i) => !!this.answers()[i]?.trim()));

  protected feedbackId(index: number) {
    return 'feedback-' + this.lessonId() + '-' + this.kind() + '-' + index;
  }

  protected reveal(index: number) {
    this.revealed.update(current => new Set(current).add(index));
  }

  protected insert(char: string) {
    const index = this.active();
    this.change(index, (this.answers()[index] ?? '') + char);
  }

  protected change(index: number, value: string) {
    this.checked.set(false);
    this.wrong.update(current => new Set([...current].filter(i => i !== index)));
    this.revealed.update(current => new Set([...current].filter(i => i !== index)));
    const gaps = this.kind() === 'gaps';
    const anchor = gaps ? `handbook-gap-${index}` : `handbook-translation-${index}`;
    this.updateState(prev => gaps
      ? { ...prev, gapInputs: { ...prev.gapInputs, [index]: value }, gapSolved: prev.gapSolved.filter(i => i !== index) }
      : { ...prev, translationInputs: { ...prev.translationInputs, [index]: value },
          translationSolved: prev.translationSolved.filter(i => i !== index) }, anchor);
  }

  protected check(event?: Event) {
    if ((event instanceof KeyboardEvent && (event.isComposing || event.repeat)) || !this.canCheck()) return;
    event?.preventDefault();
    const { solved, wrong } = checkAnswers(this.items(), this.answers());
    this.wrong.set(new Set(wrong));
    this.checked.set(true);
    const gaps = this.kind() === 'gaps';
    const anchor = gaps ? 'handbook-practice-gaps' : 'handbook-practice-translations';
    this.updateState(prev => gaps ? { ...prev, gapSolved: solved } : { ...prev, translationSolved: solved }, anchor);
  }
}
