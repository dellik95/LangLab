import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { Component, computed, inject, input, model, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { DictionaryResponseDto, UserWordDto } from '../../../core/vocabulary/vocabulary.models';
import { UiBadge, UiButton, UiCard, UiIcon, UiSelect, UiSelectOption, UiStateBox } from '../../../shared/ui';
import { UiInteractiveText } from '../../../shared/ui/word-popover/ui-interactive-text';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';

@Component({
  selector: 'll-vocabulary-dictionary-tab',
  host: { class: 'block space-y-5' },
  imports: [
    TranslatePipe,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    UiInteractiveText,
    UiSelect,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './vocabulary-dictionary-tab.html',
})
export class VocabularyDictionaryTab {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly i18n = inject(I18nStore);

  readonly activeLanguage = input.required<string>();
  readonly dictionary = input<DictionaryResponseDto | null>(null);
  readonly loading = input(false);

  readonly searchQuery = model('');
  readonly levelFilter = model<string | null>(null);
  readonly statusFilter = model<string | null>(null);
  readonly favoritesOnly = model(false);

  readonly changed = output<string | null>();
  readonly errorOccurred = output<string>();
  readonly importStarterRequested = output<void>();

  protected readonly editingWordId = signal<string | null>(null);
  protected readonly editTranslation = signal('');
  protected readonly editExample = signal('');
  protected readonly savingEdit = signal(false);

  protected readonly levelOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '', label: this.i18n.translate('catalog.allLevels') },
    ...this.languageStore.levelOptions(),
  ]);

  protected readonly statusOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '', label: this.i18n.translate('vocab.statusAll') },
    { value: 'due', label: this.i18n.translate('vocab.statusDue') },
    { value: 'learning', label: this.i18n.translate('vocab.statusLearning') },
    { value: 'mastered', label: this.i18n.translate('vocab.statusMastered') },
  ]);

  protected onLevelChange(val: string): void {
    this.levelFilter.set(val || null);
  }

  protected onStatusChange(val: string): void {
    this.statusFilter.set(val || null);
  }

  protected async toggleFavorite(word: UserWordDto): Promise<void> {
    try {
      await firstValueFrom(this.vocabApi.patchWord(word.id, { isFavorite: !word.isFavorite }));
      this.changed.emit(null);
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    }
  }

  protected startEdit(word: UserWordDto): void {
    this.editingWordId.set(word.id);
    this.editTranslation.set(word.translation);
    this.editExample.set(word.example);
  }

  protected cancelEdit(): void {
    this.editingWordId.set(null);
  }

  protected async saveEdit(wordId: string): Promise<void> {
    if (this.savingEdit()) return;
    this.savingEdit.set(true);
    try {
      await firstValueFrom(
        this.vocabApi.patchWord(wordId, {
          translation: this.editTranslation().trim(),
          example: this.editExample().trim(),
        }),
      );
      this.editingWordId.set(null);
      this.changed.emit(null);
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    } finally {
      this.savingEdit.set(false);
    }
  }

  protected async deleteWord(wordId: string): Promise<void> {
    try {
      await firstValueFrom(this.vocabApi.deleteWord(wordId));
      this.changed.emit(null);
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    }
  }

  protected formatDaysInterval(days: number): string {
    if (days < 1) {
      return this.i18n.translate('controls.min', { count: this.i18n.formatNumber(Math.max(1, Math.round(days * 24 * 60))) });
    }
    return this.i18n.translate('controls.day', { count: this.i18n.formatNumber(days, { maximumFractionDigits: 1 }) });
  }
}
