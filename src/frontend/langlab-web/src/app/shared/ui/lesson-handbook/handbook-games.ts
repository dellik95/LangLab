import { Component, computed, input, signal } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { type StudyCardMode, UiCardModeSwitcher } from '../card-mode-switcher/ui-card-mode-switcher';
import { UiCardSpeedBlitz } from '../card-speed-blitz/ui-card-speed-blitz';
import { UiFlashcardDeck } from '../flashcard-deck/ui-flashcard-deck';
import { UiIcon } from '../icon/ui-icon';
import { UiListeningQuiz } from '../listening-quiz/ui-listening-quiz';
import { UiMemoryMatchGrid } from '../memory-match-grid/ui-memory-match-grid';
import { UiQuizletLearn } from '../quizlet-learn/ui-quizlet-learn';
import { UiSentenceBuilder } from '../sentence-builder/ui-sentence-builder';
import { UiWordMatchGame } from '../word-match-game/ui-word-match-game';
import { UiWordScramble } from '../word-scramble/ui-word-scramble';
import type { HandbookGamesConfig, MatchAttempt, SentenceAttempt, TrainerChange } from './handbook.models';

export type CardStudyMode = Exclude<StudyCardMode, 'srs'>;

@Component({
  selector: 'll-handbook-games',
  imports: [
    TranslatePipe,
    UiCardModeSwitcher,
    UiFlashcardDeck,
    UiIcon,
    UiQuizletLearn,
    UiMemoryMatchGrid,
    UiCardSpeedBlitz,
    UiBadge,
    UiWordMatchGame,
    UiSentenceBuilder,
    UiListeningQuiz,
    UiWordScramble,
  ],
  host: { class: 'contents' },
  templateUrl: './handbook-games.html',
})
export class HandbookGames extends HandbookPart {
  readonly gamesConfig = input<HandbookGamesConfig | null>(null);
  readonly variant = input<'tabs' | 'cards'>('cards');
  readonly heading = input<string>('');
  readonly builderMode = input(false);

  protected readonly cardMode = signal<StudyCardMode>('flashcards');
  protected readonly hasQuizletModes = computed(() => this.flashcards().length >= 3);
  protected readonly deckStorageKey = computed(
    () => `${this.context().lessonId || 'lesson'}-${this.targetLanguage()}`,
  );

  protected readonly showFlashcards = computed(() => this.gamesConfig()?.showFlashcards !== false);
  protected readonly showWordMatch = computed(() => this.gamesConfig()?.showWordMatch !== false);
  protected readonly showSentenceBuilder = computed(() => this.gamesConfig()?.showSentenceBuilder !== false);
  protected readonly showListeningQuiz = computed(() => this.gamesConfig()?.showListeningQuiz !== false);
  protected readonly showWordScramble = computed(() => this.gamesConfig()?.showWordScramble !== false);

  protected readonly flashcards = computed(() =>
    this.showFlashcards() ? this.context().model.flashcards : [],
  );
  protected readonly allCards = computed(() => this.context().model.flashcards);
  protected readonly matchPairs = computed(() =>
    this.showWordMatch() ? this.context().model.matchPairs : [],
  );
  protected readonly sentenceBuilderItems = computed(() =>
    this.showSentenceBuilder() ? this.context().model.sentences : [],
  );
  protected readonly hasListeningQuiz = computed(
    () => this.showListeningQuiz() && this.speechSupported() && this.allCards().length >= 3,
  );
  protected readonly hasWordScramble = computed(
    () =>
      this.showWordScramble() &&
      this.allCards().some((c) => {
        const clean = c.target.trim().replace(/^[¡¿"'«»]+|[.,!?;:"'«»]+$/g, '').trim();
        return clean.length >= 3 && clean.length <= 12 && !clean.includes(' ');
      }),
  );
  protected readonly hasGames = computed(
    () =>
      this.matchPairs().length >= 3 ||
      this.sentenceBuilderItems().length > 0 ||
      this.hasListeningQuiz() ||
      this.hasWordScramble(),
  );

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
    this.updateState(
      (prev) => ({ ...prev, matchAttempt: change.attempt, matchGameDone: change.completed }),
      'handbook-games',
      change.reset,
    );
  }

  protected onSentenceAttempt(change: TrainerChange<SentenceAttempt>): void {
    this.updateState(
      (prev) => ({ ...prev, sentenceAttempt: change.attempt, sentenceGameDone: change.completed }),
      'handbook-games',
      change.reset,
    );
  }

  protected readonly activeSpeakingText = computed(() =>
    this.speech.isSpeaking() ? this.speech.speakingText() : null,
  );
}
