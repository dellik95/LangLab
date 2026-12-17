import { ChangeDetectorRef, Component, computed, ElementRef, inject, input, linkedSignal, model, viewChild, viewChildren } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { DEFAULT_LOCALES } from '../../../core/constants/app.constants';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';

@Component({
  selector: 'll-char-palette-input',
  imports: [TranslatePipe],
  templateUrl: './char-palette-input.html',
})
export class CharPaletteInput {
  private readonly changeDetector = inject(ChangeDetectorRef);
  private readonly registry = inject(LanguageRegistryStore);
  private readonly inputRef = viewChild<ElementRef<HTMLInputElement>>('answerInput');

  readonly inputId = input('target-answer-input');
  readonly label = input<string | null>(null);
  readonly placeholder = input('');
  readonly targetLanguage = input<string>(DEFAULT_LOCALES.defaultTarget);
  readonly value = model<string>('');

  protected readonly profile = computed(() => this.registry.findByCode(this.targetLanguage()));
  protected readonly specialChars = computed(() => this.profile().specialChars);

  protected readonly activeIndex = linkedSignal({ source: this.specialChars, computation: () => 0 });
  private readonly buttons = viewChildren<ElementRef<HTMLButtonElement>>('character');

  protected navigate(event: KeyboardEvent, index: number): void {
    const count = this.specialChars().length;
    const step = this.profile().writingDirection === 'rtl' ? -1 : 1;
    let next: number;
    switch (event.key) {
      case 'Home': next = 0; break;
      case 'End': next = count - 1; break;
      case 'ArrowLeft': next = (index - step + count) % count; break;
      case 'ArrowRight': next = (index + step + count) % count; break;
      default: return;
    }
    event.preventDefault();
    this.activeIndex.set(next);
    // Enter can return to the input and Tab can re-enter the toolbar before the next render.
    this.changeDetector.detectChanges();
    this.buttons()[next].nativeElement.focus();
  }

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
