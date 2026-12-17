import { Component, computed, DestroyRef, inject, input, linkedSignal, output, signal } from '@angular/core';
import { SpeechService } from '../../../core/speech/speech.service';
import { HandbookDocument, LessonProgressChangeEvent, parseProgressState } from './handbook.models';
import { HandbookAction, prepareHandbook, score, transition } from './handbook-progress';
import type { HandbookMode, HandbookView } from './handbook-part';
import { HandbookHeader } from './handbook-header';
import { HandbookTheory } from './handbook-theory';
import { HandbookGames } from './handbook-games';
import { HandbookPractice } from './handbook-practice';
import { HandbookAssessment } from './handbook-assessment';
import { HandbookSummary } from './handbook-summary';

@Component({
  selector: 'll-lesson-handbook',
  imports: [HandbookHeader, HandbookTheory, HandbookGames, HandbookPractice, HandbookAssessment, HandbookSummary],
  templateUrl: './ui-lesson-handbook.html',
})
export class UiLessonHandbook {
  readonly lessonId = input.required<string>();
  readonly title = input.required<string>();
  readonly summary = input<string>('');
  readonly moduleTitle = input<string>('');
  readonly targetLanguage = input<string>('es');
  readonly handbook = input.required<HandbookDocument>();
  readonly initialStateJson = input<string | null>(null);
  readonly initialCompleted = input(false);
  readonly mode = input<HandbookMode>('preview');
  readonly saveStatus = input<'idle' | 'pending' | 'saved' | 'queued' | 'failed' | 'conflict'>('idle');
  readonly nextLessonId = input<string | null>(null);

  readonly progressChange = output<LessonProgressChangeEvent>();

  private readonly model = computed(() => prepareHandbook(this.handbook()));
  protected readonly revision = computed(() => [{ id: this.lessonId(), model: this.model(), mode: this.mode() }]);
  protected readonly phonetics = signal(true);
  private readonly session = linkedSignal(() => {
    this.revision();
    return { state: parseProgressState(this.initialStateJson()), completed: this.initialCompleted() };
  });
  private readonly score = computed(() => score(this.model(), this.session()));
  protected readonly view = computed<HandbookView>(() => ({
    mode: this.mode(), lessonId: this.lessonId(), language: this.targetLanguage(), model: this.model(),
    session: this.session(), score: this.score(), phonetics: this.phonetics(),
  }));

  constructor() {
    const speech = inject(SpeechService);
    inject(DestroyRef).onDestroy(() => speech.stop());
  }

  protected apply(action: HandbookAction) {
    const { session, event } = transition(this.model(), this.session(), action);
    this.session.set(session);
    if (this.mode() === 'student') this.progressChange.emit(event);
  }
}
