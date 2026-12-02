import { Component, computed, inject, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { PracticeApiService } from '../../../core/practice/practice-api.service';
import {
  AccentPolicyValue,
  AdminExerciseDto,
  ExerciseDifficultyValue,
  ExerciseTypeValue,
} from '../../../core/practice/practice.models';
import {
  CharPaletteInput,
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiPageHeader,
  UiStateBox,
} from '../../../shared/ui';

@Component({
  selector: 'll-admin-exercises-page',
  imports: [
    CharPaletteInput,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiPageHeader,
    UiStateBox,
  ],
  templateUrl: './admin-exercises-page.html',
})
export class AdminExercisesPage {
  private readonly practiceApi = inject(PracticeApiService);

  protected readonly search = signal('');
  protected readonly filterType = signal<ExerciseTypeValue | null>(null);
  protected readonly filterLevel = signal<string | null>(null);
  protected readonly refreshTick = signal(0);

  protected readonly showCreator = signal(false);
  protected readonly creating = signal(false);
  protected readonly createError = signal<string | null>(null);
  protected readonly createSuccess = signal(false);

  // Creator form signals
  protected readonly newType = signal<ExerciseTypeValue>('FillInBlank');
  protected readonly newLevel = signal('A1');
  protected readonly newDifficulty = signal<ExerciseDifficultyValue>('Easy');
  protected readonly newAccentPolicy = signal<AccentPolicyValue>('Lenient');
  protected readonly newTopic = signal('');
  protected readonly newPrompt = signal('');
  protected readonly newSentence = signal('');
  protected readonly newAcceptedAnswer = signal('');
  protected readonly newHint = signal('');
  protected readonly newExplanation = signal('');
  protected readonly newOptions = signal<string[]>(['', '', '', '']);
  protected readonly newCorrectIndex = signal(0);

  protected readonly exerciseTypes: readonly ExerciseTypeValue[] = [
    'MultipleChoice',
    'FillInBlank',
    'TrueFalse',
    'WordOrder',
    'Matching',
    'Translation',
  ];

  protected readonly exercisesResource = resource({
    params: () => ({
      q: this.search().trim() || null,
      type: this.filterType(),
      level: this.filterLevel(),
      tick: this.refreshTick(),
    }),
    loader: ({ params }) =>
      firstValueFrom(
        this.practiceApi.searchAdminExercises({
          q: params.q,
          type: params.type,
          level: params.level,
          page: 1,
          pageSize: 50,
        }),
      ),
  });

  protected readonly exercises = computed<readonly AdminExerciseDto[]>(
    () => this.exercisesResource.value()?.items ?? [],
  );

  protected onOptionChange(index: number, val: string): void {
    this.newOptions.update((arr) => arr.map((v, i) => (i === index ? val : v)));
  }

  protected async onCreate(event: Event): Promise<void> {
    event.preventDefault();
    if (this.creating()) return;

    this.createError.set(null);
    this.createSuccess.set(false);

    const prompt = this.newPrompt().trim();
    if (!prompt) {
      this.createError.set('admin.exercisePromptRequired');
      return;
    }

    const type = this.newType();
    let payloadJson = '{}';
    let answerKeyJson = '{}';
    let options: string[] | null = null;

    if (type === 'MultipleChoice') {
      const cleaned = this.newOptions().map((o) => o.trim()).filter((o) => o.length > 0);
      if (cleaned.length < 2) {
        this.createError.set('admin.exerciseOptionsRequired');
        return;
      }
      const idx = Math.max(0, Math.min(this.newCorrectIndex(), cleaned.length - 1));
      options = cleaned;
      payloadJson = JSON.stringify({ options: cleaned });
      answerKeyJson = JSON.stringify({ correctIndex: idx, correctText: cleaned[idx] });
    } else if (type === 'TrueFalse') {
      payloadJson = JSON.stringify({ statement: this.newSentence().trim() || prompt });
      answerKeyJson = JSON.stringify({ correct: this.newCorrectIndex() === 0 });
    } else {
      const accepted = this.newAcceptedAnswer()
        .split('|')
        .map((s) => s.trim())
        .filter((s) => s.length > 0);
      if (accepted.length === 0) {
        this.createError.set('admin.exerciseAnswerRequired');
        return;
      }
      if (type === 'FillInBlank') {
        payloadJson = JSON.stringify({ sentence: this.newSentence().trim() || prompt, blankCount: 1 });
        answerKeyJson = JSON.stringify({ acceptedAnswers: [accepted] });
      } else {
        payloadJson = JSON.stringify({
          sourceText: this.newSentence().trim() || prompt,
          direction: 'InstructionToTarget',
        });
        answerKeyJson = JSON.stringify({ acceptedAnswers: accepted });
      }
    }

    this.creating.set(true);
    try {
      await firstValueFrom(
        this.practiceApi.createAdminExercise({
          targetLanguage: 'es',
          instructionLocale: 'uk',
          levelCode: this.newLevel(),
          type,
          difficulty: this.newDifficulty(),
          accentPolicy: this.newAccentPolicy(),
          topic: this.newTopic().trim() || 'Загальна практика',
          prompt,
          hint: this.newHint().trim() || null,
          explanation: this.newExplanation().trim(),
          payloadJson,
          answerKeyJson,
          status: 'Published',
          direction: type === 'Translation' ? 'InstructionToTarget' : null,
          options,
        }),
      );
      this.createSuccess.set(true);
      this.newPrompt.set('');
      this.newSentence.set('');
      this.newAcceptedAnswer.set('');
      this.newHint.set('');
      this.newExplanation.set('');
      this.showCreator.set(false);
      this.refreshTick.update((t) => t + 1);
    } catch {
      this.createError.set('common.errorGeneric');
    } finally {
      this.creating.set(false);
    }
  }
}
