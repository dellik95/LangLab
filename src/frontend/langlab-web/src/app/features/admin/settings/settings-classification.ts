import type {
  FeatureFlagDto,
  SystemSettingDto,
} from '../../../core/admin/system-operations-api.service';

const SECURITY_CATEGORY_RE = /^(security|auth|authentication|oidc|sso|smtp|email|mail|secrets?)$/i;
const SECURITY_KEY_RE = /^(oidc|auth|security|sso|smtp|mail)\./i;
const SECURITY_FLAG_RE = /^(oidc|auth|security|sso)\./i;

export interface OidcProviderMeta {
  readonly labelKey: string;
  readonly hintKey: string;
  readonly badge: string;
}

const OIDC_PROVIDER_META: Readonly<Record<string, OidcProviderMeta>> = {
  'oidc.google.enabled': {
    labelKey: 'admin.securityOidcGoogle',
    hintKey: 'admin.securityOidcGoogleHint',
    badge: 'Google OAuth 2.0',
  },
  'oidc.microsoft.enabled': {
    labelKey: 'admin.securityOidcMicrosoft',
    hintKey: 'admin.securityOidcMicrosoftHint',
    badge: 'Microsoft Entra ID',
  },
  'oidc.apple.enabled': {
    labelKey: 'admin.securityOidcApple',
    hintKey: 'admin.securityOidcAppleHint',
    badge: 'Sign in with Apple',
  },
};

export function isSecuritySetting(setting: SystemSettingDto): boolean {
  return (
    setting.isSecret ||
    SECURITY_CATEGORY_RE.test(setting.category.trim()) ||
    SECURITY_KEY_RE.test(setting.key.trim())
  );
}

export function isSecurityFlag(flag: FeatureFlagDto): boolean {
  return SECURITY_FLAG_RE.test(flag.key.trim());
}

export function partitionSettings(settings: readonly SystemSettingDto[]): {
  readonly general: readonly SystemSettingDto[];
  readonly security: readonly SystemSettingDto[];
} {
  const general: SystemSettingDto[] = [];
  const security: SystemSettingDto[] = [];
  for (const item of settings) {
    if (isSecuritySetting(item)) {
      security.push(item);
    } else {
      general.push(item);
    }
  }
  return { general, security };
}

export function partitionFeatureFlags(flags: readonly FeatureFlagDto[]): {
  readonly general: readonly FeatureFlagDto[];
  readonly security: readonly FeatureFlagDto[];
} {
  const general: FeatureFlagDto[] = [];
  const security: FeatureFlagDto[] = [];
  for (const item of flags) {
    if (isSecurityFlag(item)) {
      security.push(item);
    } else {
      general.push(item);
    }
  }
  return { general, security };
}

export function getOidcProviderMeta(key: string): OidcProviderMeta | null {
  return OIDC_PROVIDER_META[key.trim().toLowerCase()] ?? null;
}
