import type { AiQuotaSummaryDto } from './ai.models';
import {
  AI_UI_LIMITS,
  formatCompactCount,
  isAiAgentAvailable,
  isTokenQuotaExhausted,
  isTranslationQuotaExhausted,
} from './ai-quota.helpers';

function makeQuota(overrides: Partial<AiQuotaSummaryDto> = {}): AiQuotaSummaryDto {
  return {
    agentKey: 'translator',
    periodKey: '2026-12',
    monthlyTokenLimit: 100_000,
    usedTokens: 0,
    reservedTokens: 0,
    remainingTokens: 100_000,
    monthlySpendCapUsd: 5,
    spentUsd: 0,
    provider: 'Mock',
    region: 'westeurope',
    euDataResidencyEnforced: true,
    monthlyTranslationCharacterLimit: 50_000,
    usedTranslationCharacters: 0,
    remainingTranslationCharacters: 50_000,
    ...overrides,
  };
}

describe('ai-quota.helpers', () => {
  it('detects exhausted AI token quota cleanly', () => {
    expect(isTokenQuotaExhausted(null)).toBe(false);
    expect(isTokenQuotaExhausted(makeQuota({ remainingTokens: 1 }))).toBe(false);
    expect(isTokenQuotaExhausted(makeQuota({ remainingTokens: 0 }))).toBe(true);
  });

  it('detects exhausted cloud translation character quota cleanly', () => {
    expect(isTranslationQuotaExhausted(null)).toBe(false);
    expect(isTranslationQuotaExhausted(makeQuota({ remainingTranslationCharacters: 10 }))).toBe(false);
    expect(isTranslationQuotaExhausted(makeQuota({ remainingTranslationCharacters: 0 }))).toBe(true);
  });

  it('detects AI runtime availability cleanly', () => {
    expect(isAiAgentAvailable(null)).toBe(false);
    expect(isAiAgentAvailable(makeQuota({ isAvailable: false }))).toBe(false);
    expect(isAiAgentAvailable(makeQuota({ isAvailable: true }))).toBe(true);
    expect(isAiAgentAvailable(makeQuota())).toBe(true);
  });

  it('formats compact counts using the configured threshold', () => {
    expect(formatCompactCount(AI_UI_LIMITS.compactNumberThreshold - 1)).toBe('999');
    expect(formatCompactCount(AI_UI_LIMITS.compactNumberThreshold)).toBe('1.0k');
    expect(formatCompactCount(50_000)).toBe('50.0k');
  });
});
