import { I18nStore } from '../../../core/i18n/i18n.store';
import { DOCUMENT } from '@angular/common';
import { Component, computed, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { newActionId } from '../../../core/api/action-id';
import { normalizeHttpError } from '../../../core/api/api-error.model';
import { HttpStatus } from '../../../core/constants/app.constants';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { StudentProgressStore } from '../../../core/progress/student-progress.store';
import { SpeechService } from '../../../core/speech/speech.service';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import {
  CompleteSrsSessionResponse,
  DueReviewCardDto,
  DueReviewsQueueDto,
  SrsRatingValue,
} from '../../../core/vocabulary/vocabulary.models';
import { UiBadge, UiButton, UiCard, UiIcon, UiProgressBar, UiStateBox } from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';

type CardDisplayMode = 'classic' | 'cloze';
const DRAG_THRESHOLD_PX = 5;
const MIN_SESSION_SECONDS = 15;
const MILLISECONDS_PER_SECOND = 1000;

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
    UiIcon,
    UiProgressBar,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './vocabulary-flashcards-tab.html',
})
export class VocabularyFlashcardsTab {
  private readonly i18n = inject(I18nStore);
  private pendingRating?: { cardId: string; version?: number; rating: SrsRatingValue; requestId: string };
  private readonly document = inject(DOCUMENT);
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly progressStore = inject(StudentProgressStore);
  private readonly speech = inject(SpeechService);

  readonly activeLanguage = input.required<string>();
  readonly dueQueue = input<DueReviewsQueueDto | null>(null);
  readonly loading = input(false);

  readonly sessionCompleted = output<void>();
  readonly queueRefreshRequested = output<void>();
  readonly switchToDictionary = output<void>();
  readonly importStarterRequested = output<void>();
  readonly errorOccurred = output<string>();

  protected readonly cardMode = signal<CardDisplayMode>('classic');
  protected readonly cardIndex = signal(0);
  protected readonly cardFlipped = signal(false);
  protected readonly ratingBusy = signal(false);
  protected readonly reviewedInSession = signal(0);
  protected readonly srsSessionDone = signal<CompleteSrsSessionResponse | null>(null);

  protected readonly pendingCompletion = signal<{ key: string; count: number; seconds: number } | null>(null);
  private srsSessionKey = newActionId();
  private srsStartedAt = Date.now();
  private pointerDownPos: { x: number; y: number } | null = null;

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

  protected readonly speakableCardText = computed(() => {
    const card = this.currentCard();
    if (!card) return '';
    return this.cardMode() === 'cloze' && card.example ? card.example : card.lemma;
  });

  protected flipCard(): void {
    this.cardFlipped.update((v) => !v);
  }

  protected onCardPointerDown(event: PointerEvent): void {
    if (event.button !== 0) return;
    this.pointerDownPos = { x: event.clientX, y: event.clientY };
  }

  protected onCardClick(event: MouseEvent): void {
    const target = event.target as HTMLElement | null;
    if (
      target?.closest(
        'button, a, input, textarea, select, ll-speak-button, [data-no-flip], [role="menuitem"], [role="dialog"]',
      )
    ) {
      this.pointerDownPos = null;
      return;
    }

    if (this.pointerDownPos) {
      const dx = Math.abs(event.clientX - this.pointerDownPos.x);
      const dy = Math.abs(event.clientY - this.pointerDownPos.y);
      this.pointerDownPos = null;
      if (dx > DRAG_THRESHOLD_PX || dy > DRAG_THRESHOLD_PX) {
        return;
      }
    }

    const selectedText = this.document.defaultView?.getSelection()?.toString().trim() ?? '';
    if (selectedText.length > 0) {
      return;
    }

    this.flipCard();
  }

  protected onCardEnter(event: Event): void {
    const target = event.target as HTMLElement | null;
    if (target?.closest('button, a, input, textarea, select')) {
      return;
    }
    event.preventDefault();
    this.flipCard();
  }

  protected async rateCurrentCard(rating: SrsRatingValue): Promise<void> {
    const card = this.currentCard();
    const totalCards = this.dueQueue()?.cards.length ?? 0;
    if (!card || this.ratingBusy() || this.pendingCompletion() || this.srsSessionDone()) return;

    const pending = this.pendingRating;
    const attempt = pending && pending.cardId === card.userWordId && pending.version === card.version && pending.rating === rating
      ? pending
      : { cardId: card.userWordId, version: card.version, rating, requestId: newActionId() };
    this.pendingRating = attempt;
    this.ratingBusy.set(true);
    try {
      await firstValueFrom(this.vocabApi.rateCard(attempt.cardId, attempt.requestId, rating, attempt.version));
      this.pendingRating = undefined;
      this.reviewedInSession.update((n) => n + 1);

      const nextIndex = this.cardIndex() + 1;
      this.cardFlipped.set(false);

      if (nextIndex < totalCards) {
        this.cardIndex.set(nextIndex);
        return;
      }

      this.pendingCompletion.set({
        key: this.srsSessionKey,
        count: this.reviewedInSession(),
        seconds: Math.max(MIN_SESSION_SECONDS, Math.round((Date.now() - this.srsStartedAt) / MILLISECONDS_PER_SECOND)),
      });
    } catch (error) {
      if (normalizeHttpError(error).status === HttpStatus.Conflict) {
        this.pendingRating = undefined;
        this.cardIndex.set(0);
        this.cardFlipped.set(false);
        this.queueRefreshRequested.emit();
      }
      this.errorOccurred.emit('common.errorGeneric');
      return;
    } finally {
      this.ratingBusy.set(false);
    }
    await this.finishSession();
  }

  protected async finishSession(): Promise<void> {
    const completion = this.pendingCompletion();
    if (!completion || this.ratingBusy()) return;
    this.ratingBusy.set(true);
    try {
      const completed = await firstValueFrom(
        this.vocabApi.completeSrsSession(completion.key, completion.count, completion.seconds),
      );
      this.srsSessionDone.set(completed);
      this.pendingCompletion.set(null);
      this.sessionCompleted.emit();
      void this.progressStore.loadRewards(this.activeLanguage());
    } catch {
      // The final rating is already saved. Offer to retry only the original session summary.
      this.errorOccurred.emit('common.errorGeneric');
    } finally {
      this.ratingBusy.set(false);
    }
  }

  protected restartQueue(): void {
    this.cardIndex.set(0);
    this.cardFlipped.set(false);
    this.reviewedInSession.set(0);
    this.srsSessionDone.set(null);
    this.srsSessionKey = newActionId();
    this.srsStartedAt = Date.now();
    this.sessionCompleted.emit();
  }

  protected formatDaysInterval(days: number): string {
    if (days < 1) {
      return this.i18n.translate('controls.min', { count: this.i18n.formatNumber(Math.max(1, Math.round(days * 24 * 60))) });
    }
    return this.i18n.translate('controls.day', { count: this.i18n.formatNumber(days, { maximumFractionDigits: 1 }) });
  }

  protected onKeyDown(event: KeyboardEvent): void {
    if (this.srsSessionDone() || this.pendingCompletion()) return;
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
      const text = this.speakableCardText();
      if (text) {
        void this.speech.speak(text, this.activeLanguage());
      }
      return;
    }

    if (this.cardFlipped() && !this.ratingBusy()) {
      const ratingMap: Record<string, SrsRatingValue> = {
        '1': 'Again',
        '2': 'Hard',
        '3': 'Good',
        '4': 'Easy',
      };
      const rating = ratingMap[event.key];
      if (rating) {
        event.preventDefault();
        void this.rateCurrentCard(rating);
      }
    }
  }
}
