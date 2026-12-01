import { Component, computed, input, model, output, signal } from '@angular/core';
import { TranslationLangCode, TranslationResultDto } from '../../../core/ai/ai.models';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge, UiButton, UiCard, UiSpeakButton } from '../../../shared/ui';

@Component({
  selector: 'll-translator-workspace-card',
  host: { class: 'block' },
  imports: [TranslatePipe, UiBadge, UiButton, UiCard, UiSpeakButton],
  templateUrl: './translator-workspace-card.html',
})
export class TranslatorWorkspaceCard {
  readonly sourceLanguage = model.required<TranslationLangCode>();
  readonly targetLanguage = model.required<TranslationLangCode>();
  readonly sourceText = model.required<string>();
  readonly contextText = model<string>('');
  readonly levelCode = model<string>('A1');

  readonly result = input<TranslationResultDto | null>(null);
  readonly isStale = input(false);
  readonly translating = input(false);
  readonly savingWord = input(false);
  readonly savedMainPhrase = input(false);

  readonly translateRequested = output<void>();
  readonly swapRequested = output<void>();
  readonly saveMainPhraseRequested = output<void>();

  protected readonly showContext = signal(false);
  protected readonly copied = signal(false);
  protected readonly levels = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'] as const;

  protected readonly charCount = computed(() => this.sourceText().length);
  protected readonly canTranslate = computed(
    () => this.sourceText().trim().length > 0 && this.sourceText().length <= 500 && !this.translating(),
  );

  protected readonly sourceOptions = computed<readonly TranslationLangCode[]>(() =>
    this.targetLanguage() === 'es' ? ['uk', 'en'] : ['es'],
  );

  protected readonly targetOptions = computed<readonly TranslationLangCode[]>(() =>
    this.sourceLanguage() === 'es' ? ['uk', 'en'] : ['es'],
  );

  protected onSourceLangChange(event: Event): void {
    const val = (event.target as HTMLSelectElement).value as TranslationLangCode;
    this.sourceLanguage.set(val);
    if (val === 'es' && this.targetLanguage() === 'es') {
      this.targetLanguage.set('uk');
    } else if (val !== 'es') {
      this.targetLanguage.set('es');
    }
  }

  protected onTargetLangChange(event: Event): void {
    const val = (event.target as HTMLSelectElement).value as TranslationLangCode;
    this.targetLanguage.set(val);
    if (val === 'es' && this.sourceLanguage() === 'es') {
      this.sourceLanguage.set('uk');
    } else if (val !== 'es') {
      this.sourceLanguage.set('es');
    }
  }

  protected onSourceInput(event: Event): void {
    this.sourceText.set((event.target as HTMLTextAreaElement).value);
  }

  protected onContextInput(event: Event): void {
    this.contextText.set((event.target as HTMLInputElement).value);
  }

  protected onLevelChange(event: Event): void {
    this.levelCode.set((event.target as HTMLSelectElement).value);
  }

  protected onKeydown(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && event.key === 'Enter' && this.canTranslate()) {
      event.preventDefault();
      this.translateRequested.emit();
    }
  }

  protected clearInput(): void {
    this.sourceText.set('');
  }

  protected async copyTranslation(): Promise<void> {
    const text = this.result()?.translation;
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 1800);
    } catch {
      // Clipboard unavailable in restricted browser context
    }
  }

  protected langLabelKey(code: TranslationLangCode): string {
    switch (code) {
      case 'es':
        return 'ai.langEs';
      case 'en':
        return 'ai.langEn';
      default:
        return 'ai.langUk';
    }
  }
}
