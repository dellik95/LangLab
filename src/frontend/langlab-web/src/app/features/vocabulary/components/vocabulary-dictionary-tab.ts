import { reviewInterval } from '../review-interval';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { Component, computed, inject, input, model, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { DictionaryResponseDto, UserWordDto, VocabularyDeckDto } from '../../../core/vocabulary/vocabulary.models';
import { UiBadge, UiButton, UiCard, UiIcon, UiSelect, UiSelectOption, UiStateBox } from '../../../shared/ui';
import { UiInteractiveText } from '../../../shared/ui/word-popover/ui-interactive-text';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { deckColorStyle, deckIconName } from './vocabulary-deck-styles';
import { VocabularyDeckModal } from './vocabulary-deck-modal';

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
    VocabularyDeckModal,
  ],
  templateUrl: './vocabulary-dictionary-tab.html',
})
export class VocabularyDictionaryTab {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly i18n = inject(I18nStore);

  readonly activeLanguage = input.required<string>();
  readonly dictionary = input<DictionaryResponseDto | null>(null);
  readonly decks = input<readonly VocabularyDeckDto[]>([]);
  readonly unassignedCount = input(0);
  readonly loading = input(false);

  readonly searchQuery = model('');
  readonly levelFilter = model<string | null>(null);
  readonly statusFilter = model<string | null>(null);
  readonly favoritesOnly = model(false);
  readonly selectedDeckId = model<string | null>(null);
  readonly unassignedOnly = model(false);

  readonly changed = output<string | null>();
  readonly errorOccurred = output<string>();
  readonly importStarterRequested = output<void>();
  readonly studyDeckRequested = output<string>();

  protected readonly deckColorStyle = deckColorStyle;
  protected readonly deckIconName = deckIconName;
  protected readonly deckMap = computed(() => new Map(this.decks().map((d) => [d.id, d])));

  protected readonly selectedWordIds = signal<ReadonlySet<string>>(new Set());
  protected readonly bulkTargetDeckId = signal('');
  protected readonly bulkBusy = signal(false);
  protected readonly assignWordId = signal<string | null>(null);
  protected readonly createDeckOpen = signal(false);
  protected readonly autoOrganizing = signal(false);

  protected readonly deckSelectOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '', label: this.i18n.translate('vocab.chooseDeckPlaceholder') },
    ...this.decks().map((d) => ({ value: d.id, label: d.title })),
  ]);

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

  protected readonly formatDaysInterval = reviewInterval();

  protected selectAllWords(): void {
    this.selectedDeckId.set(null);
    this.unassignedOnly.set(false);
  }

  protected selectUnassigned(): void {
    this.selectedDeckId.set(null);
    this.unassignedOnly.set(true);
  }

  protected selectDeckFilter(deckId: string): void {
    this.unassignedOnly.set(false);
    this.selectedDeckId.set(this.selectedDeckId() === deckId ? null : deckId);
  }

  protected toggleWordSelection(wordId: string): void {
    this.selectedWordIds.update((prev) => {
      const next = new Set(prev);
      if (next.has(wordId)) next.delete(wordId);
      else next.add(wordId);
      return next;
    });
  }

  protected clearSelection(): void {
    this.selectedWordIds.set(new Set());
  }

  protected selectedIdsArray(): readonly string[] {
    return Array.from(this.selectedWordIds());
  }

  protected async addSelectedToDeck(): Promise<void> {
    const deckId = this.bulkTargetDeckId();
    const ids = this.selectedIdsArray();
    if (!deckId || ids.length === 0 || this.bulkBusy()) return;
    this.bulkBusy.set(true);
    try {
      await firstValueFrom(this.vocabApi.addWordsToDeck(deckId, ids));
      this.selectedWordIds.set(new Set());
      this.bulkTargetDeckId.set('');
      this.changed.emit('vocab.wordsAddedToDeck');
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    } finally {
      this.bulkBusy.set(false);
    }
  }

  protected async toggleWordInDeck(word: UserWordDto, deckId: string): Promise<void> {
    const inDeck = word.deckIds?.includes(deckId) ?? false;
    try {
      if (inDeck) {
        await firstValueFrom(this.vocabApi.removeWordFromDeck(deckId, word.id));
      } else {
        await firstValueFrom(this.vocabApi.addWordsToDeck(deckId, [word.id]));
      }
      this.changed.emit(null);
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    }
  }

  protected async onAutoOrganize(): Promise<void> {
    if (this.autoOrganizing()) return;
    this.autoOrganizing.set(true);
    try {
      await firstValueFrom(this.vocabApi.autoOrganizeDecks(this.activeLanguage()));
      this.changed.emit('vocab.decksAutoOrganized');
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    } finally {
      this.autoOrganizing.set(false);
    }
  }

  protected onQuickDeckCreated(): void {
    this.selectedWordIds.set(new Set());
    this.changed.emit('vocab.deckSaved');
  }
}
