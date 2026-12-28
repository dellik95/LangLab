import { describe, expect, it } from 'vitest';
import type {
  FeatureFlagDto,
  SystemSettingDto,
} from '../../../core/admin/system-operations-api.service';
import {
  getOidcProviderMeta,
  isSecurityFlag,
  isSecuritySetting,
  partitionFeatureFlags,
  partitionSettings,
} from './settings-classification';

describe('settings-classification', () => {
  const sampleSettings: readonly SystemSettingDto[] = [
    {
      key: 'ai.monthly_cap',
      category: 'AI',
      displayValue: '50',
      isSecret: false,
      version: 1,
      updatedAtUtc: '2026-12-25T10:00:00Z',
    },
    {
      key: 'smtp.api_key',
      category: 'Email',
      displayValue: '********',
      isSecret: true,
      version: 2,
      updatedAtUtc: '2026-12-25T10:00:00Z',
    },
    {
      key: 'auth.session_ttl_hours',
      category: 'Security',
      displayValue: '24',
      isSecret: false,
      version: 1,
      updatedAtUtc: '2026-12-25T10:00:00Z',
    },
  ];

  const sampleFlags: readonly FeatureFlagDto[] = [
    {
      key: 'oidc.google.enabled',
      scope: 'Global',
      targetLanguage: null,
      enabled: true,
      description: 'Google sign-in',
      version: 1,
      updatedAtUtc: '2026-12-25T10:00:00Z',
    },
    {
      key: 'ai.tutor.enabled',
      scope: 'Global',
      targetLanguage: null,
      enabled: true,
      description: 'AI Tutor',
      version: 1,
      updatedAtUtc: '2026-12-25T10:00:00Z',
    },
  ];

  it('partitions settings cleanly with zero overlap and zero omission', () => {
    const result = partitionSettings(sampleSettings);
    expect(result.general.map((s) => s.key)).toEqual(['ai.monthly_cap']);
    expect(result.security.map((s) => s.key)).toEqual(['smtp.api_key', 'auth.session_ttl_hours']);
    expect(result.general.length + result.security.length).toBe(sampleSettings.length);
    expect(isSecuritySetting(sampleSettings[0])).toBe(false);
    expect(isSecuritySetting(sampleSettings[1])).toBe(true);
    expect(isSecuritySetting(sampleSettings[2])).toBe(true);
  });

  it('partitions feature flags cleanly into product vs OIDC/security flags', () => {
    const result = partitionFeatureFlags(sampleFlags);
    expect(result.general.map((f) => f.key)).toEqual(['ai.tutor.enabled']);
    expect(result.security.map((f) => f.key)).toEqual(['oidc.google.enabled']);
    expect(result.general.length + result.security.length).toBe(sampleFlags.length);
    expect(isSecurityFlag(sampleFlags[0])).toBe(true);
    expect(isSecurityFlag(sampleFlags[1])).toBe(false);
  });

  it('resolves known OIDC provider metadata and returns null for unknown keys', () => {
    expect(getOidcProviderMeta('oidc.google.enabled')?.badge).toBe('Google OAuth 2.0');
    expect(getOidcProviderMeta('oidc.microsoft.enabled')?.badge).toBe('Microsoft Entra ID');
    expect(getOidcProviderMeta('oidc.apple.enabled')?.badge).toBe('Sign in with Apple');
    expect(getOidcProviderMeta('custom.flag')).toBeNull();
  });
});
