export type MistakeSourceTypeValue = 'PracticeExercise' | 'SrsCard';

export interface UserMistakeDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly sourceType: MistakeSourceTypeValue;
  readonly sourceId: string;
  readonly promptPreview: string;
  readonly expectedAnswer: string;
  readonly lastSubmittedAnswer: string | null;
  readonly wrongCount: number;
  readonly consecutiveCorrectCount: number;
  readonly requiredCorrectCount: number;
  readonly lastMistakeAtUtc: string;
}

export interface MistakesQueueDto {
  readonly targetLanguage: string;
  readonly activeCount: number;
  readonly activePracticeCount: number;
  readonly activeSrsCount: number;
  readonly masteredCount: number;
  readonly recommendMicroSession: boolean;
  readonly items: readonly UserMistakeDto[];
}
