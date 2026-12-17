import { Component, computed } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiFlashcardDeck } from '../flashcard-deck/ui-flashcard-deck';
import { UiSentenceBuilder } from '../sentence-builder/ui-sentence-builder';
import { UiWordMatchGame } from '../word-match-game/ui-word-match-game';
import type { MatchAttempt, SentenceAttempt, TrainerChange } from './handbook.models';

@Component({
  selector: 'll-handbook-games',
  imports: [TranslatePipe, UiFlashcardDeck, UiBadge, UiWordMatchGame, UiSentenceBuilder],
  host: { class: 'contents' },
  templateUrl: './handbook-games.html',
})
export class HandbookGames extends HandbookPart {
  protected readonly flashcards = computed(() => this.context().model.flashcards);
  protected readonly matchPairs = computed(() => this.context().model.matchPairs);
  protected readonly sentenceBuilderItems = computed(() => this.context().model.sentences);
  protected readonly hasGames = computed(() => this.context().model.hasPairs || !!this.sentenceBuilderItems().length);

  protected markWordStudiedFromDeck(word: string): void {
    if (this.isWordStudied(word)) return;
    this.updateState(
      (prev) => ({
        ...prev,
        studiedWords: [...prev.studiedWords, word],
      }),
      'handbook-flashcards',
    );
  }

  protected onMatchAttempt(change: TrainerChange<MatchAttempt>): void {
    this.updateState(prev => ({ ...prev, matchAttempt: change.attempt, matchGameDone: change.completed }),
      'handbook-games', change.reset);
  }

  protected onSentenceAttempt(change: TrainerChange<SentenceAttempt>): void {
    this.updateState(prev => ({ ...prev, sentenceAttempt: change.attempt, sentenceGameDone: change.completed }),
      'handbook-games', change.reset);
  }

  protected readonly activeSpeakingText = computed(() =>
    this.speech.isSpeaking() ? this.speech.speakingText() : null,
  );
}
