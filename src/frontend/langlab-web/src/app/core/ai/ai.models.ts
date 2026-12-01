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
