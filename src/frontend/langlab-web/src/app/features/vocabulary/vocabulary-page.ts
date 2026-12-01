import { Component, computed, inject, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { SpeechService } from '../../core/speech/speech.service';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import {
  CompleteSrsSessionResponse,
  DueReviewCardDto,
  LessonLexemeItemDto,
  SrsRatingValue,
  UserWordDto,
} from '../../core/vocabulary/vocabulary.models';
import {
  CharPaletteInput,
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiPageHeader,
  UiStatCard,
  UiStateBox,
} from '../../shared/ui';

type VocabularyTab = 'dictionary' | 'flashcards' | 'lists';
type CardDisplayMode = 'classic' | 'cloze';

@Component({
  selector: 'll-vocabulary-page',
  imports: [
    CharPaletteInput,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiPageHeader,
    UiStatCard,
    UiStateBox,
  ],
  templateUrl: './vocabulary-page.html',
  host: {
    '(window:keydown)': 'onKeyDown($event)',
  },
})
export class VocabularyPage {
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly sessionStore = inject(SessionStore);
  private readonly progressStore = inject(StudentProgressStore);
  protected readonly speech = inject(SpeechService);

  protected readonly activeTab = signal<VocabularyTab>('dictionary');
  protected readonly refreshTick = signal(0);

  // Dictionary Filters & Add Form
  protected readonly searchQuery = signal('');
  protected readonly levelFilter = signal<string | null>(null);
  protected readonly statusFilter = signal<string | null>(null);
  protected readonly favoritesOnly = signal(false);

  protected readonly showAddForm = signal(false);
  protected readonly addingWord = signal(false);
  protected readonly importingStarter = signal(false);
  protected readonly actionNotice = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);

  protected readonly newLemma = signal('');
  protected readonly newTranslation = signal('');
  protected readonly newExample = signal('');
  protected readonly newTopic = signal('');
  protected readonly newLevel = signal('A1');
  protected readonly newPos = signal('noun');

  // Inline Edit State
  protected readonly editingWordId = signal<string | null>(null);
  protected readonly editTranslation = signal('');
  protected readonly editExample = signal('');
  protected readonly savingEdit = signal(false);

  // FSRS-5 Flashcards Session State
  protected readonly cardMode = signal<CardDisplayMode>('classic');
  protected readonly cardIndex = signal(0);
  protected readonly cardFlipped = signal(false);
  protected readonly ratingBusy = signal(false);
  protected readonly reviewedInSession = signal(0);
  protected readonly goodOrEasyCount = signal(0);
  protected readonly srsSessionDone = signal<CompleteSrsSessionResponse | null>(null);
  private srsSessionKey = `srs-${Date.now()}`;
  private srsStartedAt = Date.now();

  protected readonly activeLanguage = computed(
    () => this.sessionStore.user()?.activeTargetLanguage ?? 'es',
  );

  protected readonly dictionaryResource = resource({
    params: () => ({
      language: this.activeLanguage(),
      q: this.searchQuery().trim() || null,
      level: this.levelFilter(),
      status: this.statusFilter(),
      favoritesOnly: this.favoritesOnly(),
      tick: this.refreshTick(),
    }),
    loader: ({ params }) => firstValueFrom(this.vocabApi.getDictionary(params)),
  });

  protected readonly dueQueueResource = resource({
    params: () => ({
      language: this.activeLanguage(),
      tick: this.refreshTick(),
    }),
    loader: ({ params }) => firstValueFrom(this.vocabApi.getDueReviews(params.language, 20)),
  });

  protected readonly curatedLexemesResource = resource({
    params: () => ({
      language: this.activeLanguage(),
      tick: this.refreshTick(),
    }),
    loader: ({ params }) => firstValueFrom(this.vocabApi.getCuratedLexemes(params.language)),
  });

  protected readonly dictionary = computed(() => this.dictionaryResource.value() ?? null);
  protected readonly dueQueue = computed(() => this.dueQueueResource.value() ?? null);
  protected readonly curatedLexemes = computed<readonly LessonLexemeItemDto[]>(
    () => this.curatedLexemesResource.value() ?? [],
  );

  protected readonly currentCard = computed<DueReviewCardDto | null>(() => {
    const cards = this.dueQueue()?.cards ?? [];
    const idx = this.cardIndex();
    return idx >= 0 && idx < cards.length ? cards[idx] : null;
  });

  protected readonly srsProgressPercent = computed(() => {
    const total = this.dueQueue()?.cards.length ?? 0;
    if (total === 0) return 0;
    return Math.min(100, Math.round((this.reviewedInSession() / total) * 100));
  });

  protected setTab(tab: VocabularyTab): void {
    this.activeTab.set(tab);
    this.actionNotice.set(null);
    this.actionError.set(null);
    if (tab === 'flashcards') {
      this.resetSrsSessionCounters();
    }
  }

  protected speakSpanish(text: string): void {
    if (!text.trim()) return;
    void this.speech.speak(text, 'es-ES');
  }

  protected async onAddWord(event: Event): Promise<void> {
    event.preventDefault();
    if (this.addingWord()) return;

    const lemma = this.newLemma().trim();
    const translation = this.newTranslation().trim();
    if (!lemma || !translation) {
      this.actionError.set('vocab.validationRequired');
      return;
    }

    this.addingWord.set(true);
    this.actionError.set(null);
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
      this.actionNotice.set('vocab.wordAdded');
      this.refreshTick.update((t) => t + 1);
    } catch {
      this.actionError.set('common.errorGeneric');
    } finally {
      this.addingWord.set(false);
    }
  }

  protected async onImportStarterPack(): Promise<void> {
    if (this.importingStarter()) return;
    this.importingStarter.set(true);
    this.actionError.set(null);
    try {
      await firstValueFrom(this.vocabApi.importStarterPack(this.activeLanguage()));
      this.actionNotice.set('vocab.starterImported');
      this.refreshTick.update((t) => t + 1);
    } catch {
      this.actionError.set('common.errorGeneric');
    } finally {
      this.importingStarter.set(false);
    }
  }

  protected async onSaveCuratedLexeme(lex: LessonLexemeItemDto): Promise<void> {
    if (lex.savedUserWordId) return;
    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          lexemeId: lex.lexemeId,
          sourceType: 'StarterPack',
        }),
      );
      this.actionNotice.set('vocab.wordAdded');
      this.refreshTick.update((t) => t + 1);
    } catch {
      this.actionError.set('common.errorGeneric');
    }
  }

  protected async toggleFavorite(word: UserWordDto): Promise<void> {
    try {
      await firstValueFrom(
        this.vocabApi.patchWord(word.id, { isFavorite: !word.isFavorite }),
      );
      this.refreshTick.update((t) => t + 1);
    } catch {
      this.actionError.set('common.errorGeneric');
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
      this.refreshTick.update((t) => t + 1);
    } finally {
      this.savingEdit.set(false);
    }
  }

  protected async deleteWord(wordId: string): Promise<void> {
    try {
      await firstValueFrom(this.vocabApi.deleteWord(wordId));
      this.refreshTick.update((t) => t + 1);
    } catch {
      this.actionError.set('common.errorGeneric');
    }
  }

  protected flipCard(): void {
    this.cardFlipped.update((v) => !v);
  }

  protected async rateCurrentCard(rating: SrsRatingValue): Promise<void> {
    const card = this.currentCard();
    const totalCards = this.dueQueue()?.cards.length ?? 0;
    if (!card || this.ratingBusy()) return;

    this.ratingBusy.set(true);
    this.actionError.set(null);
    const reqId = `rev-${card.userWordId}-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`;

    try {
      await firstValueFrom(this.vocabApi.rateCard(card.userWordId, reqId, rating));
      this.reviewedInSession.update((n) => n + 1);
      if (rating === 'Good' || rating === 'Easy') {
        this.goodOrEasyCount.update((n) => n + 1);
      }

      const nextIndex = this.cardIndex() + 1;
      this.cardFlipped.set(false);

      if (nextIndex >= totalCards) {
        const durationSec = Math.max(15, Math.round((Date.now() - this.srsStartedAt) / 1000));
        const completed = await firstValueFrom(
          this.vocabApi.completeSrsSession(
            this.srsSessionKey,
            this.reviewedInSession(),
            durationSec,
          ),
        );
        this.srsSessionDone.set(completed);
        this.refreshTick.update((t) => t + 1);
        void this.progressStore.loadRewards(this.activeLanguage());
      } else {
        this.cardIndex.set(nextIndex);
      }
    } catch {
      this.actionError.set('common.errorGeneric');
    } finally {
      this.ratingBusy.set(false);
    }
  }

  protected restartFlashcardsQueue(): void {
    this.resetSrsSessionCounters();
    this.refreshTick.update((t) => t + 1);
  }

  protected formatDaysInterval(days: number): string {
    if (days < 1) {
      return `${Math.max(1, Math.round(days * 24 * 60))} хв`;
    }
    const rounded = Math.round(days * 10) / 10;
    return `${rounded} дн.`;
  }

  protected onKeyDown(event: KeyboardEvent): void {
    if (this.activeTab() !== 'flashcards' || this.srsSessionDone()) return;
    const target = event.target as HTMLElement | null;
    if (target?.tagName === 'INPUT' || target?.tagName === 'TEXTAREA') return;

    const card = this.currentCard();
    if (!card) return;

    if (event.code === 'Space') {
      event.preventDefault();
      this.flipCard();
      return;
    }

    if (event.key.toLowerCase() === 'r') {
      event.preventDefault();
      this.speakSpanish(this.cardMode() === 'cloze' && card.example ? card.example : card.lemma);
      return;
    }

    if (this.cardFlipped() && !this.ratingBusy()) {
      if (event.key === '1') {
        event.preventDefault();
        void this.rateCurrentCard('Again');
      } else if (event.key === '2') {
        event.preventDefault();
        void this.rateCurrentCard('Hard');
      } else if (event.key === '3') {
        event.preventDefault();
        void this.rateCurrentCard('Good');
      } else if (event.key === '4') {
        event.preventDefault();
        void this.rateCurrentCard('Easy');
      }
    }
  }

  private resetSrsSessionCounters(): void {
    this.cardIndex.set(0);
    this.cardFlipped.set(false);
    this.reviewedInSession.set(0);
    this.goodOrEasyCount.set(0);
    this.srsSessionDone.set(null);
    this.srsSessionKey = `srs-${Date.now()}-${Math.random().toString(36).slice(2, 6)}`;
    this.srsStartedAt = Date.now();
  }
}
