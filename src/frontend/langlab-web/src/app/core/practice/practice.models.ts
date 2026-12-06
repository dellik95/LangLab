export type ExerciseTypeValue =
  | 'MultipleChoice'
  | 'FillInBlank'
  | 'TrueFalse'
  | 'WordOrder'
  | 'Matching'
  | 'Translation'
  | 'Conjugation'
  | 'Dictation'
  | 'ReadingComprehension'
  | 'ErrorCorrection'
  | 'FreeWriting'
  | 'RoleplayPrompt'
  | 'SpokenResponse';

export type ExerciseDifficultyValue = 'Easy' | 'Medium' | 'Hard';
export type AccentPolicyValue = 'Lenient' | 'Strict';
export type TranslationDirectionValue = 'TargetToInstruction' | 'InstructionToTarget';
export type ExerciseSessionStatusValue = 'InProgress' | 'Completed' | 'Abandoned';

export interface PublicExercisePromptDto {
  readonly exerciseId: string;
  readonly version: number;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly type: ExerciseTypeValue;
  readonly difficulty: ExerciseDifficultyValue;
  readonly accentPolicy: AccentPolicyValue;
  readonly direction: TranslationDirectionValue | null;
  readonly topic: string;
  readonly prompt: string;
  readonly hasHint: boolean;
  readonly hint: string | null;
  readonly payload: Record<string, unknown>;
}

export interface GradeItemFeedbackDto {
  readonly index: number;
  readonly isCorrect: boolean;
  readonly accentWarning: boolean;
  readonly submitted: string;
  readonly expected: string;
}

export interface GradeRubricCriterionDto {
  readonly name: string;
  readonly score: number;
  readonly maxScore: number;
  readonly comment: string;
}

export interface GradeResultDto {
  readonly isCorrect: boolean;
  readonly score: number;
  readonly maxScore: number;
  readonly accentWarning: boolean;
  readonly usedHint: boolean;
  readonly canonicalAnswer: string;
  readonly acceptableAnswers: readonly string[];
  readonly explanation: string;
  readonly itemFeedback: readonly GradeItemFeedbackDto[];
  readonly gradeStatus?: string;
  readonly rubricSummary?: string | null;
  readonly suggestions?: readonly string[] | null;
  readonly rubricFeedback?: readonly GradeRubricCriterionDto[] | null;
  readonly transcript?: string | null;
}

export interface ExerciseSessionItemDto {
  readonly sessionItemId: string;
  readonly exerciseId: string;
  readonly exerciseVersion: number;
  readonly position: number;
  readonly prompt: PublicExercisePromptDto;
  readonly isAnswered: boolean;
  readonly isCorrect: boolean;
  readonly score: number;
  readonly usedHint: boolean;
  readonly accentWarning: boolean;
  readonly lastFeedback: GradeResultDto | null;
  readonly isSkipped?: boolean;
  readonly gradeStatus?: string;
  readonly draftAnswerJson?: string | null;
  readonly audioUrl?: string | null;
  readonly hasTranscript?: boolean;
}

export interface SkipSessionItemResponse {
  readonly sessionId: string;
  readonly sessionItemId: string;
  readonly answeredItems: number;
  readonly totalItems: number;
  readonly nextItemIndex: number;
  readonly allItemsAnswered: boolean;
}

export interface DictationTranscriptDto {
  readonly sessionItemId: string;
  readonly transcript: string;
  readonly targetLanguage: string;
}

export interface ExerciseSessionDto {
  readonly sessionId: string;
  readonly targetLanguage: string;
  readonly lessonId: string | null;
  readonly courseSlug: string | null;
  readonly mode: string;
  readonly status: ExerciseSessionStatusValue;
  readonly sourceSessionId: string | null;
  readonly startedAtUtc: string;
  readonly completedAtUtc: string | null;
  readonly totalItems: number;
  readonly answeredItems: number;
  readonly correctItems: number;
  readonly currentItemIndex: number;
  readonly scorePercent: number;
  readonly xpAwarded: number;
  readonly errorCount: number;
  readonly items: readonly ExerciseSessionItemDto[];
}

export interface StartExerciseSessionRequest {
  readonly lessonId?: string | null;
  readonly courseSlug?: string | null;
  readonly mode?: string | null;
  readonly exerciseType?: ExerciseTypeValue | null;
  readonly levelCode?: string | null;
  readonly count?: number | null;
}

export interface SubmitSessionAnswerRequest {
  readonly sessionItemId: string;
  readonly requestId: string;
  readonly answer: unknown;
  readonly usedHint: boolean;
}

export interface SubmitSessionAnswerResponse {
  readonly sessionId: string;
  readonly sessionItemId: string;
  readonly grade: GradeResultDto;
  readonly answeredItems: number;
  readonly totalItems: number;
  readonly nextItemIndex: number;
  readonly allItemsAnswered: boolean;
  readonly duplicateRequest: boolean;
}

export interface CompleteSessionResponse {
  readonly sessionId: string;
  readonly status: ExerciseSessionStatusValue;
  readonly totalItems: number;
  readonly correctItems: number;
  readonly scorePercent: number;
  readonly errorCount: number;
  readonly xpAwarded: number;
  readonly dailyGoalBonusXp: number;
  readonly totalXp: number;
  readonly currentStreak: number;
  readonly durationSeconds: number;
  readonly completedAtUtc: string;
}

export interface PracticeModeSummaryDto {
  readonly modeKey: string;
  readonly exerciseType: ExerciseTypeValue | null;
  readonly availableCount: number;
  readonly levels: readonly string[];
}

export interface RecentPracticeSessionDto {
  readonly sessionId: string;
  readonly mode: string;
  readonly status: ExerciseSessionStatusValue;
  readonly totalItems: number;
  readonly correctItems: number;
  readonly scorePercent: number;
  readonly xpAwarded: number;
  readonly errorCount: number;
  readonly startedAtUtc: string;
  readonly completedAtUtc: string | null;
}

export interface PracticeOverviewDto {
  readonly targetLanguage: string;
  readonly totalExercisesAvailable: number;
  readonly completedSessionsThisWeek: number;
  readonly weeklyGoalSessions: number;
  readonly weeklyGoalPercent: number;
  readonly activeSessionId: string | null;
  readonly activeSessionAnswered: number;
  readonly activeSessionTotal: number;
  readonly modes: readonly PracticeModeSummaryDto[];
  readonly recentSessions: readonly RecentPracticeSessionDto[];
}

export interface AdminExerciseDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelScale: string;
  readonly levelCode: string;
  readonly type: ExerciseTypeValue;
  readonly difficulty: ExerciseDifficultyValue;
  readonly accentPolicy: AccentPolicyValue;
  readonly direction: TranslationDirectionValue | null;
  readonly topic: string;
  readonly prompt: string;
  readonly hint: string | null;
  readonly explanation: string;
  readonly payloadJson: string;
  readonly answerKeyJson: string;
  readonly status: 'Draft' | 'Published' | 'Archived';
  readonly version: number;
  readonly options: readonly string[];
  readonly linkedLessonIds: readonly string[];
  readonly createdAtUtc: string;
  readonly updatedAtUtc: string;
}

export interface PagedAdminExercisesResponse {
  readonly items: readonly AdminExerciseDto[];
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly totalPages: number;
}

export interface CreateAdminExerciseRequest {
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly type: ExerciseTypeValue;
  readonly difficulty: ExerciseDifficultyValue;
  readonly accentPolicy: AccentPolicyValue;
  readonly topic: string;
  readonly prompt: string;
  readonly hint: string | null;
  readonly explanation: string;
  readonly payloadJson: string;
  readonly answerKeyJson: string;
  readonly status: 'Draft' | 'Published' | 'Archived';
  readonly direction?: TranslationDirectionValue | null;
  readonly options?: readonly string[] | null;
}

export interface UpdateAdminExerciseRequest {
  readonly expectedVersion: number;
  readonly levelCode: string;
  readonly type: ExerciseTypeValue;
  readonly difficulty: ExerciseDifficultyValue;
  readonly accentPolicy: AccentPolicyValue;
  readonly topic: string;
  readonly prompt: string;
  readonly hint: string | null;
  readonly explanation: string;
  readonly payloadJson: string;
  readonly answerKeyJson: string;
  readonly status: 'Draft' | 'Published' | 'Archived';
  readonly direction?: TranslationDirectionValue | null;
  readonly options?: readonly string[] | null;
}
