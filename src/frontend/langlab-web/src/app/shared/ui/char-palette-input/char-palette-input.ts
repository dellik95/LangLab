import { Component, computed, ElementRef, inject, input, model, viewChild } from '@angular/core';
import { DEFAULT_LOCALES } from '../../../core/constants/app.constants';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';

@Component({
  selector: 'll-char-palette-input',
  templateUrl: './char-palette-input.html',
})
export class CharPaletteInput {
  private readonly registry = inject(LanguageRegistryStore);
  private readonly inputRef = viewChild<ElementRef<HTMLInputElement>>('answerInput');

  readonly inputId = input('target-answer-input');
  readonly label = input<string | null>(null);
  readonly placeholder = input('');
  readonly paletteAriaLabel = input('Special characters');
  readonly targetLanguage = input<string>(DEFAULT_LOCALES.defaultTarget);
  readonly value = model<string>('');

  protected readonly profile = computed(() => this.registry.findByCode(this.targetLanguage()));
  protected readonly specialChars = computed(() => this.profile().specialChars);

  protected onInput(event: Event): void {
    const target = event.target as HTMLInputElement;
    this.value.set(target.value);
  }

  protected insertCharacter(character: string): void {
    const inputEl = this.inputRef()?.nativeElement;
    const current = this.value();

    if (!inputEl) {
      this.value.set(current + character);
      return;
    }

    const start = inputEl.selectionStart ?? current.length;
    const end = inputEl.selectionEnd ?? start;
    const nextValue = current.slice(0, start) + character + current.slice(end);
    const nextCaret = start + character.length;

    this.value.set(nextValue);
    inputEl.value = nextValue;
    inputEl.focus();
    inputEl.setSelectionRange(nextCaret, nextCaret);
  }
}
