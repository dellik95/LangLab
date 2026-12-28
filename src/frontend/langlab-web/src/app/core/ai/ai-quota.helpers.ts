import type { AiQuotaSummaryDto } from './ai.models';

export const AI_AGENT_KEYS = {
  translator: 'translator',
  tutor: 'tutor',
  roleplay: 'roleplay',
  writingCoach: 'writing-coach',
  exerciseGenerator: 'exercise-generator',
  studyPlanner: 'study-planner',
  speakingCoach: 'speaking-coach',
} as const;

export const TRANSLATION_OPERATIONS = {
  plain: 'plain',
  explain: 'explain',
} as const;

export type TranslationOperation = (typeof TRANSLATION_OPERATIONS)[keyof typeof TRANSLATION_OPERATIONS];

export const AI_MESSAGE_ROLES = {
  assistant: 'Assistant',
  user: 'User',
} as const;

export const AI_MESSAGE_STATES = {
  completed: 'Completed',
} as const;

export const VOCAB_TRANSLATOR_DEFAULTS = {
  topic: 'AI Translator',
  partOfSpeech: 'phrase',
  sourceType: 'AiTranslator',
} as const;

export const AI_UI_LIMITS = {
  translatorMaxChars: 4000,
  translatorWarningChars: 3600,
  historyDefaultLimit: 20,
  defaultRetryAfterSeconds: 60,
  copyFeedbackDurationMs: 1800,
  compactNumberThreshold: 1000,
  vocabLemmaMaxChars: 120,
  vocabTranslationMaxChars: 200,
  vocabExampleMaxChars: 240,
  reportSnippetMaxChars: 400,
  tutorReportSnippetMaxChars: 200,
} as const;

export function isTokenQuotaExhausted(quota: AiQuotaSummaryDto | null): boolean {
  return quota !== null && quota.remainingTokens <= 0;
}

export function isAiAgentAvailable(quota: AiQuotaSummaryDto | null): boolean {
  return quota !== null && quota.isAvailable !== false;
}

export function isAiAgentUnavailable(quota: AiQuotaSummaryDto | null): boolean {
  return quota !== null && quota.isAvailable === false;
}

export function isTranslationQuotaExhausted(quota: AiQuotaSummaryDto | null): boolean {
  return (
    quota !== null &&
    quota.monthlyTranslationCharacterLimit !== undefined &&
    quota.remainingTranslationCharacters !== undefined &&
    quota.remainingTranslationCharacters <= 0
  );
}

export function formatCompactCount(value: number): string {
  return value >= AI_UI_LIMITS.compactNumberThreshold
    ? `${(value / AI_UI_LIMITS.compactNumberThreshold).toFixed(1)}k`
    : String(value);
}
