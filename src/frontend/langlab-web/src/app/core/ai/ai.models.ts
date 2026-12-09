export type TranslationLangCode = 'uk' | 'en' | 'es';

export interface TranslateTextRequest {
  readonly sourceLanguage: TranslationLangCode;
  readonly targetLanguage: TranslationLangCode;
  readonly text: string;
  readonly levelCode?: string | null;
  readonly context?: string | null;
  readonly instructionLocale?: string | null;
  readonly requestId?: string | null;
}

export interface TranslationBreakdownItemDto {
  readonly term: string;
  readonly meaning: string;
  readonly grammarNote: string;
}

export interface RelatedExpressionDto {
  readonly expression: string;
  readonly translation: string;
  readonly usageHint: string | null;
}

export interface TranslationResultDto {
  readonly provider: string;
  readonly entryId: string;
  readonly requestId: string;
  readonly sourceLanguage: TranslationLangCode;
  readonly targetLanguage: TranslationLangCode;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly sourceText: string;
  readonly translation: string;
  readonly explanation: string;
  readonly grammarBreakdown: readonly TranslationBreakdownItemDto[];
  readonly relatedExpressions: readonly RelatedExpressionDto[];
  readonly usageNote: string;
  readonly examples: readonly string[];
  readonly promptVersion: string;
  readonly model: string;
  readonly traceId: string;
  readonly fromIdempotentCache: boolean;
  readonly createdAtUtc: string;
}

export interface TranslationHistoryItemDto {
  readonly provider: string;
  readonly model: string;
  readonly promptVersion: string;
  readonly id: string;
  readonly sourceLanguage: TranslationLangCode;
  readonly targetLanguage: TranslationLangCode;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly sourceText: string;
  readonly translatedText: string;
  readonly explanation: string;
  readonly grammarBreakdown: readonly TranslationBreakdownItemDto[];
  readonly relatedExpressions: readonly RelatedExpressionDto[];
  readonly usageNote: string;
  readonly examples: readonly string[];
  readonly traceId: string;
  readonly createdAtUtc: string;
}

export interface SubmitAiReportRequest {
  readonly agentKey: string;
  readonly traceId: string;
  readonly reason: string;
  readonly snippet?: string | null;
}

export interface AiReportDto {
  readonly id: string;
  readonly agentKey: string;
  readonly traceId: string;
  readonly reason: string;
  readonly status: string;
  readonly createdAtUtc: string;
}

export interface AiQuotaSummaryDto {
  readonly agentKey: string;
  readonly periodKey: string;
  readonly monthlyTokenLimit: number;
  readonly usedTokens: number;
  readonly reservedTokens: number;
  readonly remainingTokens: number;
  readonly monthlySpendCapUsd: number;
  readonly spentUsd: number;
  readonly provider: string;
  readonly region: string;
  readonly euDataResidencyEnforced: boolean;
}

// --- AI Tutor (#40 [A03]) ---

export type TutorMode = 'practice' | 'grammar' | 'conversation' | 'correction';
export type CefrLevel = 'A1' | 'A2' | 'B1' | 'B2';

export interface CreateAiConversationRequest {
  readonly targetLanguage?: string | null;
  readonly instructionLocale?: string | null;
  readonly levelCode?: string | null;
  readonly mode?: TutorMode | null;
  readonly title?: string | null;
}

export interface AiConversationSummaryDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly mode: string;
  readonly title: string;
  readonly lastMessagePreview: string | null;
  readonly messageCount: number;
  readonly createdAtUtc: string;
  readonly updatedAtUtc: string;
}

export interface SendTutorMessageRequest {
  readonly content: string;
  readonly clientMessageId: string;
}

export interface TutorCorrectionDto {
  readonly original: string;
  readonly corrected: string;
  readonly reason: string;
}

export interface TutorVocabItemDto {
  readonly term: string;
  readonly translation: string;
  readonly example: string | null;
}

export interface AiMessageDto {
  readonly id: string;
  readonly conversationId: string;
  readonly role: 'User' | 'Assistant';
  readonly sequence: number;
  readonly content: string;
  readonly state: 'Pending' | 'Completed' | 'Failed' | 'Cancelled';
  readonly clientMessageId: string | null;
  readonly explanation: string | null;
  readonly corrections: readonly TutorCorrectionDto[];
  readonly tips: readonly string[];
  readonly usefulVocabulary: readonly TutorVocabItemDto[];
  readonly followUpPrompts: readonly string[];
  readonly promptVersion: string | null;
  readonly model: string | null;
  readonly traceId: string | null;
  readonly errorCode: string | null;
  readonly createdAtUtc: string;
}

export interface AiConversationDetailDto {
  readonly conversation: AiConversationSummaryDto;
  readonly messages: readonly AiMessageDto[];
}

export interface SendTutorMessageResponse {
  readonly conversation: AiConversationSummaryDto;
  readonly userMessage: AiMessageDto;
  readonly assistantMessage: AiMessageDto;
  readonly fromIdempotentCache: boolean;
}

// --- Personal Exercise Generator (#41 [A04]) ---

export type GeneratorExerciseType =
  | 'Mixed'
  | 'MultipleChoice'
  | 'FillInBlank'
  | 'TrueFalse'
  | 'Translation'
  | 'WordOrder';

export interface GenerateExerciseSetRequest {
  readonly topic: string;
  readonly targetLanguage?: string | null;
  readonly instructionLocale?: string | null;
  readonly levelCode?: string | null;
  readonly exerciseType?: GeneratorExerciseType | null;
  readonly count: number;
  readonly requestId?: string | null;
}

export interface GeneratedExercisePreviewDto {
  readonly id: string;
  readonly position: number;
  readonly exerciseType: string;
  readonly difficulty: string;
  readonly accentPolicy: string;
  readonly topic: string;
  readonly prompt: string;
  readonly hasHint: boolean;
  readonly payload: Readonly<Record<string, unknown>>;
  readonly aiAuthorAttribution: string;
  readonly reviewStatus: string;
}

export interface ExerciseSetSummaryDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly topic: string;
  readonly exerciseType: string;
  readonly requestedCount: number;
  readonly validatedCount: number;
  readonly status: string;
  readonly startedSessionId: string | null;
  readonly promptVersion: string | null;
  readonly model: string | null;
  readonly traceId: string | null;
  readonly createdAtUtc: string;
}

export interface ExerciseSetDetailDto {
  readonly job: ExerciseSetSummaryDto;
  readonly exercises: readonly GeneratedExercisePreviewDto[];
}

export interface StartExerciseSetResponse {
  readonly jobId: string;
  readonly sessionId: string;
  readonly itemCount: number;
  readonly reusedExistingSession: boolean;
}

// --- AI Roleplay (#88 [AI1]) ---

export interface RoleplayMissionDto {
  readonly id: string;
  readonly label: string;
  readonly completed: boolean;
}

export interface RoleplayScenarioDto {
  readonly id: string;
  readonly version: number;
  readonly targetLanguage: string;
  readonly levelCode: string;
  readonly title: string;
  readonly description: string;
  readonly studentRole: string;
  readonly agentRole: string;
  readonly goal: string;
  readonly openingLine: string;
  readonly missions: readonly RoleplayMissionDto[];
}

export interface StartRoleplayRequest {
  readonly scenarioId: string;
  readonly instructionLocale?: string;
}

export interface SendRoleplayMessageRequest {
  readonly content: string;
  readonly clientMessageId: string;
}

export interface RoleplaySummaryDto {
  readonly overallScore: number;
  readonly goalAchieved: boolean;
  readonly strongPhrases: readonly string[];
  readonly improvementTips: readonly string[];
  readonly nextStepHint: string;
  readonly completedMissionIds: readonly string[];
}

export interface RoleplaySessionSummaryDto {
  readonly id: string;
  readonly scenarioId: string;
  readonly scenarioVersion: number;
  readonly scenarioTitle: string;
  readonly conversationId: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly status: 'Active' | 'Completed';
  readonly completedMissionCount: number;
  readonly totalMissionCount: number;
  readonly createdAtUtc: string;
  readonly updatedAtUtc: string;
  readonly finishedAtUtc: string | null;
}

export interface RoleplaySessionDetailDto {
  readonly id: string;
  readonly scenario: RoleplayScenarioDto;
  readonly conversationId: string;
  readonly status: 'Active' | 'Completed';
  readonly missions: readonly RoleplayMissionDto[];
  readonly messages: readonly AiMessageDto[];
  readonly summary: RoleplaySummaryDto | null;
  readonly createdAtUtc: string;
  readonly updatedAtUtc: string;
  readonly finishedAtUtc: string | null;
}

export interface SendRoleplayMessageResponse {
  readonly session: RoleplaySessionDetailDto;
  readonly userMessage: AiMessageDto;
  readonly assistantMessage: AiMessageDto;
  readonly fromIdempotentCache: boolean;
}

// --- AI Writing Review (#89 [AI2]) ---

export type WritingType = 'essay' | 'email' | 'message' | 'story';
export type WritingAnnotationCategory = 'grammar' | 'spelling' | 'vocabulary' | 'style';

export interface WritingAnnotationDto {
  readonly start: number;
  readonly length: number;
  readonly originalText: string;
  readonly category: WritingAnnotationCategory;
  readonly replacement: string;
  readonly explanation: string;
}

export interface CreateWritingReviewRequest {
  readonly sourceText: string;
  readonly targetLanguage?: string;
  readonly instructionLocale?: string;
  readonly levelCode?: string;
  readonly writingType?: WritingType;
  readonly sourceVersion?: number;
  readonly requestId?: string;
}

export interface WritingReviewSummaryDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly writingType: string;
  readonly sourceVersion: number;
  readonly textPreview: string;
  readonly overallScore: number;
  readonly annotationCount: number;
  readonly createdAtUtc: string;
}

export interface WritingReviewDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly writingType: string;
  readonly sourceText: string;
  readonly sourceVersion: number;
  readonly correctedText: string;
  readonly overallScore: number;
  readonly grammarScore: number;
  readonly vocabularyScore: number;
  readonly coherenceScore: number;
  readonly styleScore: number;
  readonly summaryFeedback: string;
  readonly annotations: readonly WritingAnnotationDto[];
  readonly promptVersion: string;
  readonly model: string;
  readonly traceId: string;
  readonly createdAtUtc: string;
}

// --- AI Study Plan (#43 [A06]) ---

export interface GenerateStudyPlanRequest {
  readonly targetLanguage?: string;
  readonly instructionLocale?: string;
  readonly levelCode?: string;
  readonly dailyMinutesOverride?: number | null;
  readonly focusGoal?: string | null;
}

export interface StudyPlanItemDto {
  readonly id: string;
  readonly scheduledDate: string;
  readonly dayIndex: number;
  readonly position: number;
  readonly activityType: string;
  readonly title: string;
  readonly contentId: string | null;
  readonly routePath: string;
  readonly minutes: number;
  readonly reason: string;
  readonly isCompleted: boolean;
  readonly completedAtUtc: string | null;
}

export interface StudyPlanDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly version: number;
  readonly dailyMinutesBudget: number;
  readonly fromDate: string;
  readonly toDate: string;
  readonly state: 'Draft' | 'Active' | 'Superseded';
  readonly rationale: string;
  readonly promptVersion: string;
  readonly model: string;
  readonly traceId: string;
  readonly createdAtUtc: string;
  readonly acceptedAtUtc: string | null;
  readonly items: readonly StudyPlanItemDto[];
}

export interface StudyPlansOverviewDto {
  readonly activePlan: StudyPlanDto | null;
  readonly draftPlan: StudyPlanDto | null;
}

// --- AI Speaking Coach / Pronunciation (#90 [AI3]) ---

export interface SpeakingPromptDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly levelCode: string;
  readonly category: string;
  readonly targetText: string;
  readonly translation: string;
  readonly pronunciationTip: string;
}

export interface PronunciationFeedbackItemDto {
  readonly segment: string;
  readonly comment: string;
  readonly suggestion: string | null;
}

export interface CreateSpeechAttemptRequest {
  readonly expectedText: string;
  readonly promptId?: string;
  readonly targetLanguage?: string;
  readonly instructionLocale?: string;
  readonly levelCode?: string;
  readonly consentGranted: boolean;
  readonly audioBase64?: string | null;
  readonly audioContentType?: string | null;
  readonly spokenTranscriptHint?: string | null;
}

export interface SpeechAttemptSummaryDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly levelCode: string;
  readonly expectedText: string;
  readonly transcript: string;
  readonly overallScore: number;
  readonly hasAudio: boolean;
  readonly status: string;
  readonly createdAtUtc: string;
  readonly expiresAtUtc: string;
}

export interface SpeechAttemptDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly promptId: string;
  readonly expectedText: string;
  readonly transcript: string;
  readonly overallScore: number;
  readonly accuracyScore: number;
  readonly fluencyScore: number;
  readonly summaryFeedback: string;
  readonly feedbackItems: readonly PronunciationFeedbackItemDto[];
  readonly hasAudio: boolean;
  readonly audioUrl: string | null;
  readonly status: string;
  readonly consentAtUtc: string;
  readonly createdAtUtc: string;
  readonly expiresAtUtc: string;
  readonly audioDeletedAtUtc: string | null;
  readonly promptVersion: string;
  readonly model: string;
  readonly traceId: string;
}

// --- Onboarding AI Placement Test ---

export interface PlacementQuestionDto {
  readonly id: string;
  readonly levelBand: string;
  readonly skill: string;
  readonly prompt: string;
  readonly options: readonly string[];
}

export interface PlacementTestDto {
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly questions: readonly PlacementQuestionDto[];
}

export interface PlacementAnswerSubmission {
  readonly questionId: string;
  readonly selectedOptionIndex: number;
}

export interface EvaluatePlacementRequest {
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly answers: readonly PlacementAnswerSubmission[];
  readonly selfNote?: string;
}

export interface PlacementLevelBreakdownDto {
  readonly levelCode: string;
  readonly correct: number;
  readonly total: number;
}

export interface PlacementEvaluationResultDto {
  readonly recommendedLevel: string;
  readonly scorePercent: number;
  readonly correctCount: number;
  readonly totalQuestions: number;
  readonly summary: string;
  readonly strengths: readonly string[];
  readonly focusAreas: readonly string[];
  readonly breakdown: readonly PlacementLevelBreakdownDto[];
  readonly model: string;
  readonly traceId: string;
  readonly usedAiEvaluation: boolean;
}
