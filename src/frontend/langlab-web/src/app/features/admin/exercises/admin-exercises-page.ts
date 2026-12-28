import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { PracticeApiService } from '../../../core/practice/practice-api.service';
import {
  AccentPolicyValue,
  AdminExerciseDto,
  ExerciseDifficultyValue,
  ExerciseTypeValue,
} from '../../../core/practice/practice.models';
import { CharPaletteInput } from '../../../shared/ui/char-palette-input/char-palette-input';
import { UiAlert, UiBadge, UiButton, UiCard, UiField, UiIcon, UiInput, UiModal, UiPageHeader, UiSelect, UiStateBox } from '../../../shared/ui';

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
    UiIcon,
    UiInput,
    UiModal,
    UiPageHeader,
    UiSelect,
    UiStateBox,
  ],
  templateUrl: './admin-exercises-page.html',
})
export class AdminExercisesPage {
  private readonly languageStore = inject(LanguageRegistryStore);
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
  protected readonly targetLanguage = computed(() => this.languageStore.defaultLanguage()?.code ?? '');
  protected readonly newLevel = this.languageStore.levelSelection();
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
    'Conjugation',
    'Dictation',
    'ReadingComprehension',
    'ErrorCorrection',
    'FreeWriting',
    'RoleplayPrompt',
    'SpokenResponse',
  ];

  private readonly i18n = inject(I18nStore);
  private readonly typeOptions = computed(() => this.exerciseTypes.map(value => ({
    value, label: this.i18n.translate('practice.mode_' + value.toLowerCase()),
  })));
  protected readonly createTypes = computed(() => this.typeOptions().filter(o =>
    !['WordOrder', 'Matching', 'ReadingComprehension'].includes(o.value)));
  protected readonly filterTypes = computed(() => [
    { value: '', label: this.i18n.translate('admin.allExerciseTypes') }, ...this.typeOptions(),
  ]);
  protected readonly levelOptions = this.languageStore.levelOptions;
  protected readonly filterLevels = computed(() => [
    { value: '', label: this.i18n.translate('catalog.allLevels') }, ...this.levelOptions(),
  ]);
  protected readonly accentOptions = computed(() => [
    { value: 'Lenient', label: this.i18n.translate('admin.accentPolicyLenient') },
    { value: 'Strict', label: this.i18n.translate('admin.accentPolicyStrict') },
  ]);

  protected setAccent(value: string): void {
    if (value === 'Lenient' || value === 'Strict') this.newAccentPolicy.set(value);
  }

  protected setType(value: string, filter: boolean): void {
    const type = this.exerciseTypes.find(t => t === value);
    if (filter) {
      this.filterType.set(type ?? null);
    } else if (type && this.newType() !== type) {
      this.newType.set(type);
      this.newCorrectIndex.set(0);
      this.createError.set(null);
    }
  }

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

  protected openCreator(): void {
    this.createError.set(null);
    this.showCreator.set(true);
  }

  protected closeCreator(): void {
    if (this.creating()) return;
    this.createError.set(null);
    this.showCreator.set(false);
  }

  protected onOptionChange(index: number, val: string): void {
    this.newOptions.update((arr) => arr.map((v, i) => (i === index ? val : v)));
  }

  protected async onCreate(event: Event): Promise<void> {
    event.preventDefault();
    const targetLanguage = this.targetLanguage();
    if (this.creating() || !targetLanguage) return;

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
    } else if (type === 'FreeWriting' || type === 'RoleplayPrompt' || type === 'SpokenResponse') {
      const sample = this.newAcceptedAnswer().trim();
      const contextText = this.newSentence().trim() || prompt;
      if (type === 'FreeWriting') {
        payloadJson = JSON.stringify({ taskDetails: contextText, minWords: 12, isAiGraded: true });
        answerKeyJson = JSON.stringify({ sampleAnswer: sample || contextText, minWords: 12 });
      } else if (type === 'RoleplayPrompt') {
        payloadJson = JSON.stringify({ scenarioContext: contextText, npcLine: contextText, isAiGraded: true });
        answerKeyJson = JSON.stringify({ sampleAnswer: sample || contextText, npcLine: contextText });
      } else {
        payloadJson = JSON.stringify({ targetPhrase: contextText, requiresConsent: true, supportsTextFallback: true, isAiGraded: true });
        answerKeyJson = JSON.stringify({ expectedText: sample || contextText });
      }
    } else if (type === 'Conjugation') {
      const rowsRaw = this.newAcceptedAnswer()
        .split('|')
        .map((s) => s.trim())
        .filter((s) => s.length > 0);
      if (rowsRaw.length === 0) {
        this.createError.set('admin.exerciseAnswerRequired');
        return;
      }
      const rows = rowsRaw.map((entry, idx) => {
        const parts = entry.split('=').map((p) => p.trim());
        return {
          pronoun: parts.length >= 2 ? parts[0] : `#${idx + 1}`,
          acceptedAnswers: [parts.length >= 2 ? parts[1] : parts[0]],
        };
      });
      payloadJson = JSON.stringify({ verb: this.newSentence().trim() || prompt, tense: 'Presente', pronouns: rows.map((r) => r.pronoun) });
      answerKeyJson = JSON.stringify({ rows });
    } else if (type === 'Dictation') {
      const accepted = this.newAcceptedAnswer()
        .split('|')
        .map((s) => s.trim())
        .filter((s) => s.length > 0);
      if (accepted.length === 0) {
        this.createError.set('admin.exerciseAnswerRequired');
        return;
      }
      payloadJson = JSON.stringify({ hasAudio: true, supportsSlowPlayback: true });
      answerKeyJson = JSON.stringify({ audioText: accepted[0], acceptedAnswers: accepted });
    } else if (type === 'ErrorCorrection') {
      const accepted = this.newAcceptedAnswer()
        .split('|')
        .map((s) => s.trim())
        .filter((s) => s.length > 0);
      if (accepted.length === 0) {
        this.createError.set('admin.exerciseAnswerRequired');
        return;
      }
      payloadJson = JSON.stringify({ incorrectSentence: this.newSentence().trim() || prompt });
      answerKeyJson = JSON.stringify({ acceptedAnswers: accepted });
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
          targetLanguage,
          instructionLocale: this.i18n.locale(),
          levelCode: this.newLevel(),
          type,
          difficulty: this.newDifficulty(),
          accentPolicy: this.newAccentPolicy(),
          topic: this.newTopic().trim() || this.i18n.translate('notices.practice'),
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
