import { I18nStore } from '../../../core/i18n/i18n.store';
import { SessionStore } from '../../../core/session/session.store';
import { reviewInterval } from '../review-interval';
import { CardGesture, reviewShortcut } from '../review-controls';
import { ReviewSession } from '../review-session';
import { Component, computed, DestroyRef, inject, input, linkedSignal, model, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { normalizeHttpError } from '../../../core/api/api-error.model';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { StudentProgressStore } from '../../../core/progress/student-progress.store';
import { SpeechService } from '../../../core/speech/speech.service';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import {
  DueReviewCardDto,
  DueReviewsQueueDto,
  SrsRatingValue,
  UserWordDto,
  VocabularyDeckDto,
} from '../../../core/vocabulary/vocabulary.models';
import { UiBadge, UiButton, UiCard, UiCardModeSwitcher, UiIcon, UiProgressBar, UiSelect, UiSelectOption, UiStateBox } from '../../../shared/ui';
import { UiCardSpeedBlitz } from '../../../shared/ui/card-speed-blitz/ui-card-speed-blitz';
import { FlashcardItem, UiFlashcardDeck } from '../../../shared/ui/flashcard-deck/ui-flashcard-deck';
import { UiMemoryMatchGrid } from '../../../shared/ui/memory-match-grid/ui-memory-match-grid';
import { UiQuizletLearn } from '../../../shared/ui/quizlet-learn/ui-quizlet-learn';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { type VocabularyStudyMode } from './vocabulary-decks-tab';

type CardDisplayMode = 'classic' | 'cloze';

@Component({
  styleUrl: '../../../shared/ui/flashcard-deck/flip.css',
  selector: 'll-vocabulary-flashcards-tab',
  host: {
    class: 'block',
    '(window:keydown)': 'onKeyDown($event)',
  },
  imports: [
    TranslatePipe,
    UiBadge,
    UiButton,
    UiCard,
    UiCardModeSwitcher,
    UiCardSpeedBlitz,
    UiFlashcardDeck,
    UiIcon,
    UiMemoryMatchGrid,
    UiProgressBar,
    UiQuizletLearn,
    UiSelect,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './vocabulary-flashcards-tab.html',
})
export class VocabularyFlashcardsTab {
  private readonly i18n = inject(I18nStore);
  private readonly session = inject(SessionStore);
  private readonly destroy = inject(DestroyRef);
  protected readonly gesture = new CardGesture(() => this.flipCard());
  protected readonly formatDaysInterval = reviewInterval();
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly progressStore = inject(StudentProgressStore);
  private readonly speech = inject(SpeechService);

  readonly activeLanguage = input.required<string>();
  readonly dueQueue = input<DueReviewsQueueDto | null>(null);
  readonly decks = input<readonly VocabularyDeckDto[]>([]);
  readonly allWords = input<readonly UserWordDto[]>([]);
  readonly loading = input(false);

  readonly selectedDeckId = model<string | null>(null);
  readonly practiceAll = model(false);
  readonly studyMode = model<VocabularyStudyMode>('srs');

  readonly sessionCompleted = output<void>();
  readonly queueRefreshRequested = output<void>();
  readonly switchToDictionary = output<void>();
  readonly importStarterRequested = output<void>();
  readonly errorOccurred = output<string>();

  protected readonly cardMode = signal<CardDisplayMode>('classic');
  protected readonly studiedGameWords = signal<readonly string[]>([]);

  protected readonly deckFilterOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '', label: this.i18n.translate('vocab.allWordsStudyOption') },
    ...this.decks().map((d) => ({ value: d.id, label: `${d.title} (${d.wordCount})` })),
  ]);

  protected readonly gameCards = computed<readonly FlashcardItem[]>(() => {
    const deckId = this.selectedDeckId();
    const words = this.allWords();
    const scoped = deckId ? words.filter((w) => w.deckIds?.includes(deckId)) : words;
    if (scoped.length > 0) {
      return scoped.map((w) => ({
        target: w.lemma,
        translation: w.translation,
        ipa: w.pronunciationIpa,
      }));
    }
    return (this.dueQueue()?.cards ?? []).map((c) => ({
      target: c.lemma,
      translation: c.translation,
      ipa: c.pronunciationIpa,
    }));
  });

  protected readonly gameDeckKey = computed(
    () => `vocab-${this.activeLanguage()}-${this.selectedDeckId() ?? 'all'}`,
  );

  protected readonly activeSpeakingText = computed(() =>
    this.speech.isSpeaking() ? this.speech.speakingText() : null,
  );

  protected onDeckSelectChange(val: string): void {
    this.selectedDeckId.set(val || null);
  }

  protected markGameWordStudied(word: string): void {
    this.studiedGameWords.update((list) => (list.includes(word) ? list : [...list, word]));
  }

  protected speakText(text: string): void {
    void this.speech.speak(text, this.activeLanguage());
  }
  private readonly scope = computed(() => ({
    user: this.session.user()?.id, generation: this.session.sessionGeneration(), language: this.activeLanguage(),
  }));
  private readonly review = computed(() => {
    const scope = this.scope();
    return new ReviewSession(scope.user ? 'langlab:review:' + scope.user + ':' + scope.language : null);
  });
  protected readonly cardIndex = linkedSignal({ source: () => [this.scope(), this.dueQueue()], computation: () => 0 });
  protected readonly cardFlipped = linkedSignal({ source: () => this.currentCard(), computation: () => false });
  protected readonly ratingBusy = computed(() => this.review().busy());
  protected readonly reviewedInSession = computed(() => this.review().pending().count);
  protected readonly srsSessionDone = computed(() => this.review().done());
  protected readonly pendingCompletion = computed(() => this.review().pending().completion ?? null);
  protected readonly pendingRating = computed(() => this.review().pending().rating);

  protected readonly currentCard = computed<DueReviewCardDto | null>(() => {
    const queue = this.dueQueue();
    if (queue?.targetLanguage && queue.targetLanguage !== this.activeLanguage()) return null;
    const cards = queue?.cards ?? [];
    const idx = this.cardIndex();
    return idx >= 0 && idx < cards.length ? cards[idx] : null;
  });

  protected readonly srsProgressPercent = computed(() => {
    const total = this.dueQueue()?.cards.length ?? 0;
    if (total === 0) return 0;
    return Math.min(100, Math.round((this.reviewedInSession() / total) * 100));
  });

  protected readonly speakableCardText = computed(() => {
    const card = this.currentCard();
    if (!card) return '';
    return this.cardMode() === 'cloze' && card.example ? card.example : card.lemma;
  });

  protected flipCard(): void {
    this.cardFlipped.update((v) => !v);
  }

  protected async rateCurrentCard(rating: SrsRatingValue): Promise<void> {
    const review = this.review();
    const card = this.currentCard();
    const pending = this.pendingRating();
    if (review.busy() || this.pendingCompletion() || review.done() || (!card && !pending)) return;
    if (pending && pending.rating !== rating) return;
    const queue = this.dueQueue();
    const action = pending ?? review.begin(card!, rating, this.cardIndex() + 1 === queue?.cards.length);
    review.busy.set(true);
    try {
      await firstValueFrom(this.vocabApi.rateCard(action.cardId, action.requestId, action.rating, action.version));
      if (this.destroy.destroyed || review !== this.review()) return;
      review.rated();
      if (!action.last) {
        if (queue === this.dueQueue() && action.cardId === card?.userWordId && action.version === card.version) {
          this.cardIndex.update(i => i + 1);
        } else this.queueRefreshRequested.emit();
        return;
      }
    } catch (error) {
      if (this.destroy.destroyed || review !== this.review()) return;
      const { status } = normalizeHttpError(error);
      if (status >= 400 && status < 500 && status !== 408 && status !== 429) {
        review.restart();
        this.queueRefreshRequested.emit();
      }
      this.errorOccurred.emit('common.errorGeneric');
      return;
    } finally { review.busy.set(false); }
    await this.finishSession();
  }

  protected async finishSession(): Promise<void> {
    const review = this.review();
    const completion = this.pendingCompletion();
    if (!completion || review.busy()) return;
    review.busy.set(true);
    try {
      const completed = await firstValueFrom(
        this.vocabApi.completeSrsSession(completion.key, completion.count, completion.seconds),
      );
      if (this.destroy.destroyed || review !== this.review()) return;
      review.completed(completed);
      this.sessionCompleted.emit();
      void this.progressStore.loadRewards(this.activeLanguage());
    } catch {
      if (!this.destroy.destroyed && review === this.review()) this.errorOccurred.emit('common.errorGeneric');
    } finally { review.busy.set(false); }
  }

  protected restartQueue(): void {
    this.review().restart();
    this.queueRefreshRequested.emit();
  }

  protected onKeyDown(event: KeyboardEvent): void {
    if (this.studyMode() !== 'srs') return;
    if (!this.currentCard() || this.ratingBusy() || this.srsSessionDone() || this.pendingCompletion() || this.pendingRating()) return;
    const command = reviewShortcut(event);
    if (!command) return;
    event.preventDefault();
    if (command === 'flip') this.flipCard();
    else if (command === 'speak') void this.speech.speak(this.speakableCardText(), this.activeLanguage());
    else if (this.cardFlipped()) void this.rateCurrentCard(command);
  }
}
