import { inject, linkedSignal, Service } from '@angular/core';

import { SessionStore } from '../../../core/session/session.store';

export interface WordContextMenuState {
  readonly word: string;
  readonly targetLanguage: string;
  readonly contextSentence: string;
  readonly lessonId: string | null;
  readonly lessonVersion?: number;
  readonly x: number;
  readonly y: number;
}

@Service()
export class WordMenuSelection {
  readonly state = linkedSignal<number, WordContextMenuState | null>({
    source: inject(SessionStore).sessionGeneration,
    computation: () => null,
  });

  close(): void {
    this.state.set(null);
  }
}
