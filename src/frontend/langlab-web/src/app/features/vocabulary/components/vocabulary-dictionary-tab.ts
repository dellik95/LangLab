import { Component, inject, input, model, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { DictionaryResponseDto, UserWordDto } from '../../../core/vocabulary/vocabulary.models';
import {
  CharPaletteInput,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiSpeakButton,
  UiStateBox,
} from '../../../shared/ui';

@Component({
  selector: 'll-vocabulary-dictionary-tab',
  host: { class: 'block space-y-5' },
  imports: [
    CharPaletteInput,
    TranslatePipe,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './vocabulary-dictionary-tab.html',
})
export class VocabularyDictionaryTab {
  private readonly vocabApi = inject(VocabularyApiService);

  readonly activeLanguage = input.required<string>();
  readonly dictionary = input<DictionaryResponseDto | null>(null);
  readonly loading = input(false);

  readonly showAddForm = model(false);
  readonly searchQuery = model('');
  readonly levelFilter = model<string | null>(null);
  readonly statusFilter = model<string | null>(null);
  readonly favoritesOnly = model(false);

  readonly changed = output<string | null>();
  readonly errorOccurred = output<string>();
  readonly importStarterRequested = output<void>();

  protected readonly addingWord = signal(false);
  protected readonly newLemma = signal('');
  protected readonly newTranslation = signal('');
  protected readonly newExample = signal('');
  protected readonly newTopic = signal('');
  protected readonly newLevel = signal('A1');
  protected readonly newPos = signal('noun');

  protected readonly editingWordId = signal<string | null>(null);
  protected readonly editTranslation = signal('');
  protected readonly editExample = signal('');
  protected readonly savingEdit = signal(false);

  protected async onAddWord(event: Event): Promise<void> {
    event.preventDefault();
    if (this.addingWord()) return;

    const lemma = this.newLemma().trim();
    const translation = this.newTranslation().trim();
    if (!lemma || !translation) {
      this.errorOccurred.emit('vocab.validationRequired');
      return;
    }

    this.addingWord.set(true);
    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          targetLanguage: this.activeLanguage(),
          lemma,
          translation,
          example: this.newExample().trim(),
          topic: this.newTopic().trim() || 'Особисте',
          levelCode: this.newLevel(),
          partOfSpeech: this.newPos(),
          sourceType: 'Manual',
        }),
      );
      this.newLemma.set('');
      this.newTranslation.set('');
      this.newExample.set('');
      this.showAddForm.set(false);
      this.changed.emit('vocab.wordAdded');
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    } finally {
      this.addingWord.set(false);
    }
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
      return `${Math.max(1, Math.round(days * 24 * 60))} хв`;
    }
    return `${Math.round(days * 10) / 10} дн.`;
  }
}
