import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { Component, computed, inject, input, model, output, signal } from '@angular/core';
import { TranslationLangCode, TranslationResultDto } from '../../../core/ai/ai.models';
import { AI_UI_LIMITS } from '../../../core/ai/ai-quota.helpers';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge, UiButton, UiCard, UiIcon } from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';

@Component({
  selector: 'll-translator-workspace-card',
  host: { class: 'block' },
  imports: [TranslatePipe, UiBadge, UiButton, UiCard, UiIcon, UiSpeakButton],
  templateUrl: './translator-workspace-card.html',
})
export class TranslatorWorkspaceCard {
  readonly sourceLanguage = model.required<TranslationLangCode>();
  readonly targetLanguage = model.required<TranslationLangCode>();
  readonly sourceText = model.required<string>();

  readonly result = input<TranslationResultDto | null>(null);
  readonly isStale = input(false);
  readonly translating = input(false);
  readonly savingWord = input(false);
  readonly savedMainPhrase = input(false);

  readonly canExplain = input(false);
  readonly translationQuotaExhausted = input(false);
  readonly tokenQuotaExhausted = input(false);
  readonly explanationRequested = output<void>();
  readonly translateRequested = output<void>();
  readonly swapRequested = output<void>();
  readonly saveMainPhraseRequested = output<void>();

  protected readonly limits = AI_UI_LIMITS;
  protected readonly copied = signal(false);

  protected readonly charCount = computed(() => this.sourceText().length);
  protected readonly hasValidInput = computed(
    () => this.sourceText().trim().length > 0 && this.sourceText().length <= AI_UI_LIMITS.translatorMaxChars && !this.translating(),
  );
  protected readonly canTranslate = computed(
    () => this.hasValidInput() && !this.translationQuotaExhausted(),
  );
  protected readonly canRequestExplanation = computed(
    () => this.hasValidInput() && this.canExplain() && !this.tokenQuotaExhausted(),
  );

  protected readonly registry = inject(LanguageRegistryStore);
  private readonly i18n = inject(I18nStore);
  protected readonly sourceOptions = computed(() => this.optionsFor(this.targetLanguage(), this.sourceLanguage()));
  protected readonly targetOptions = computed(() => this.optionsFor(this.sourceLanguage(), this.targetLanguage()));

  private optionsFor(other: string, selected: string) {
    const choices = this.registry.instructionLocales().includes(other)
      ? this.registry.languages().map(language => language.code)
      : this.registry.instructionLocales();
    return [...new Set([...choices, selected])].filter(code => code && code !== other);
  }

  protected onSourceLangChange(event: Event): void {
    this.sourceLanguage.set((event.target as HTMLSelectElement).value);
  }

  protected onTargetLangChange(event: Event): void {
    this.targetLanguage.set((event.target as HTMLSelectElement).value);
  }

  protected onSourceInput(event: Event): void {
    this.sourceText.set((event.target as HTMLTextAreaElement).value);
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
      setTimeout(() => this.copied.set(false), AI_UI_LIMITS.copyFeedbackDurationMs);
    } catch {
      // Clipboard unavailable in restricted browser context
    }
  }

  protected canSpeak(code: string): boolean {
    return this.registry.languages().some(language => language.code === code);
  }

  protected languageLabel(code: string): string {
    const locale = this.i18n.locale();
    const language = this.registry.languages().find(lang => lang.code === code);
    const raw = language
      ? (language.displayNames?.[locale] ?? language.nativeName)
      : (() => {
          try {
            return new Intl.DisplayNames([locale], { type: 'language' }).of(code) ?? code;
          } catch {
            return code;
          }
        })();
    return raw ? raw.charAt(0).toLocaleUpperCase(locale) + raw.slice(1) : code;
  }
}
