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
