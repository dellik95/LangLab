import { computed, Directive, inject, input, output } from '@angular/core';
import { SpeechService } from '../../../core/speech/speech.service';
import { WordContextMenuService } from '../word-context-menu/word-context-menu.service';
import type { LessonProgressState } from './handbook.models';
import type { HandbookAction, HandbookSession, PreparedHandbook, score } from './handbook-progress';

export type HandbookMode = 'student' | 'demo' | 'preview';
export interface HandbookView {
  mode: HandbookMode;
  lessonId: string;
  language: string;
  model: PreparedHandbook;
  session: HandbookSession;
  score: ReturnType<typeof score>;
  phonetics: boolean;
}

@Directive()
export abstract class HandbookPart {
  readonly context = input.required<HandbookView>();
  readonly action = output<HandbookAction>();
  protected readonly lessonId = computed(() => this.context().lessonId);
  protected readonly targetLanguage = computed(() => this.context().language);
  protected readonly handbook = computed(() => this.context().model.hb);
  protected readonly state = computed(() => this.context().session.state);
  protected readonly showPhonetics = computed(() => this.context().phonetics);
  protected readonly speech = inject(SpeechService);
  protected readonly speechSupported = this.speech.supported;
  protected readonly wordContextMenu = inject(WordContextMenuService);

  protected updateState(update: (state: LessonProgressState) => LessonProgressState, anchor?: string, reset = false) {
    this.action.emit({ kind: reset ? 'reset' : 'attempt', update, anchor });
  }

  protected isWordStudied(word: string): boolean {
    return this.state().studiedWords.includes(word);
  }

  protected toggleWordStudied(word: string, speak = false, anchorId?: string): void {
    if (speak) {
      this.speak(word);
    }
    this.updateState(
      (prev) => {
        const exists = prev.studiedWords.includes(word);
        const studiedWords = exists
          ? prev.studiedWords.filter((w) => w !== word)
          : [...prev.studiedWords, word];
        return { ...prev, studiedWords };
      },
      anchorId,
    );
  }

  protected isSpeaking(text: string): boolean {
    return this.speech.isSpeakingText(text);
  }

  protected speak(text: string): void {
    void this.speech.speak(text, this.targetLanguage());
  }

  protected isTargetLanguageText(text: string): boolean {
    return this.wordContextMenu.isTargetLanguageText(text, this.targetLanguage());
  }

}
