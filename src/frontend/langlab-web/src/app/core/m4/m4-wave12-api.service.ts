import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { AuthSessionDto } from '../session/session.store';

export interface MfaStatusDto {
  readonly isEnabled: boolean;
  readonly enabledAtUtc: string | null;
  readonly remainingRecoveryCodes: number;
}

export interface MfaEnrollSetupDto {
  readonly secretBase32: string;
  readonly otpAuthUri: string;
  readonly issuer: string;
  readonly accountEmail: string;
}

export interface MfaEnabledResultDto {
  readonly isEnabled: boolean;
  readonly recoveryCodes: readonly string[];
}

export interface ExternalLoginDto {
  readonly id: string;
  readonly provider: string;
  readonly email: string;
  readonly linkedAtUtc: string;
}

export interface OidcStartResponseDto {
  readonly provider: string;
  readonly state: string;
  readonly nonce: string;
  readonly authorizationUrl: string;
  readonly expiresAtUtc: string;
}

export interface DependencyHealthDto {
  readonly name: string;
  readonly status: 'Healthy' | 'Degraded' | 'Unavailable';
  readonly latencyMs: number;
  readonly detail: string;
}

export interface SystemHealthSnapshotDto {
  readonly overallStatus: string;
  readonly checkedAtUtc: string;
  readonly dependencies: readonly DependencyHealthDto[];
}

export interface SystemStorageSnapshotDto {
  readonly mediaBytes: number;
  readonly mediaFilesCount: number;
  readonly usersCount: number;
  readonly coursesCount: number;
  readonly lessonsCount: number;
  readonly knowledgeChunksCount: number;
  readonly auditEntriesCount: number;
}

export interface SystemSettingDto {
  readonly key: string;
  readonly category: string;
  readonly displayValue: string;
  readonly isSecret: boolean;
  readonly version: number;
  readonly updatedAtUtc: string;
}

export interface FeatureFlagDto {
  readonly key: string;
  readonly scope: string;
  readonly targetLanguage: string | null;
  readonly enabled: boolean;
  readonly description: string;
  readonly version: number;
  readonly updatedAtUtc: string;
}

export interface SystemJobRunDto {
  readonly id: string;
  readonly jobType: string;
  readonly businessKey: string;
  readonly queue: string;
  readonly status: string;
  readonly attempt: number;
  readonly errorMessage: string | null;
  readonly traceId: string;
  readonly startedAtUtc: string;
  readonly completedAtUtc: string | null;
}

export interface SystemAuditEntryDto {
  readonly id: string;
  readonly actorId: string | null;
  readonly targetId: string | null;
  readonly action: string;
  readonly oldValueJson: string | null;
  readonly newValueJson: string | null;
  readonly traceId: string;
  readonly createdAtUtc: string;
}

export interface RetryJobResultDto {
  readonly jobId: string;
  readonly businessKey: string;
  readonly status: string;
  readonly attempt: number;
  readonly wasIdempotentNoOp: boolean;
}

@Service()
export class M4Wave12ApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  private url(path: string): string {
    return buildApiUrl(this.apiBaseUrl, path);
  }

  // MFA (#94 [SEC1])
  getMfaStatus(): Observable<MfaStatusDto> {
    return this.http.get<MfaStatusDto>(this.url('/api/me/security/mfa'));
  }

  beginMfaEnroll(currentPassword: string): Observable<MfaEnrollSetupDto> {
    return this.http.post<MfaEnrollSetupDto>(this.url('/api/me/security/mfa/enroll'), { currentPassword });
  }

  confirmMfaEnroll(code: string): Observable<MfaEnabledResultDto> {
    return this.http.post<MfaEnabledResultDto>(this.url('/api/me/security/mfa/confirm'), { code });
  }

  disableMfa(currentPassword: string): Observable<MfaStatusDto> {
    return this.http.post<MfaStatusDto>(this.url('/api/me/security/mfa/disable'), { currentPassword });
  }

  verifyMfaLogin(challengeToken: string, code: string): Observable<AuthSessionDto> {
    return this.http.post<AuthSessionDto>(
      this.url('/api/auth/mfa/verify'),
      { challengeToken, code },
      { withCredentials: true },
    );
  }

  // External OIDC (#94 [SEC1])
  listExternalLogins(): Observable<readonly ExternalLoginDto[]> {
    return this.http.get<readonly ExternalLoginDto[]>(this.url('/api/me/security/external-logins'));
  }

  startOidc(provider: string): Observable<OidcStartResponseDto> {
    return this.http.post<OidcStartResponseDto>(this.url(`/api/auth/oidc/${encodeURIComponent(provider)}/start`), {});
  }

  completeOidcCallback(provider: string, state: string, nonce: string, subject: string, email: string): Observable<ExternalLoginDto> {
    return this.http.post<ExternalLoginDto>(this.url(`/api/auth/oidc/${encodeURIComponent(provider)}/callback`), {
      state,
      nonce,
      subject,
      email,
    });
  }

  unlinkExternalLogin(id: string): Observable<void> {
    return this.http.delete<void>(this.url(`/api/me/security/external-logins/${id}`));
  }

  // Admin System Ops (#47 [O04])
  getSystemHealth(): Observable<SystemHealthSnapshotDto> {
    return this.http.get<SystemHealthSnapshotDto>(this.url('/api/admin/system/health'));
  }

  getSystemStorage(): Observable<SystemStorageSnapshotDto> {
    return this.http.get<SystemStorageSnapshotDto>(this.url('/api/admin/system/storage'));
  }

  listSystemJobs(limit = 30): Observable<readonly SystemJobRunDto[]> {
    return this.http.get<readonly SystemJobRunDto[]>(this.url(`/api/admin/system/jobs?limit=${limit}`));
  }

  retrySystemJob(id: string): Observable<RetryJobResultDto> {
    return this.http.post<RetryJobResultDto>(this.url(`/api/admin/system/jobs/${id}/retry`), {});
  }

  listSystemSettings(): Observable<readonly SystemSettingDto[]> {
    return this.http.get<readonly SystemSettingDto[]>(this.url('/api/admin/system/settings'));
  }

  updateSystemSetting(key: string, value: string, expectedVersion: number): Observable<SystemSettingDto> {
    return this.http.patch<SystemSettingDto>(this.url(`/api/admin/system/settings/${encodeURIComponent(key)}`), {
      value,
      expectedVersion,
    });
  }

  listFeatureFlags(): Observable<readonly FeatureFlagDto[]> {
    return this.http.get<readonly FeatureFlagDto[]>(this.url('/api/admin/system/feature-flags'));
  }

  listSystemAudit(traceId = '', limit = 50): Observable<readonly SystemAuditEntryDto[]> {
    const qs = new URLSearchParams({ limit: String(limit) });
    if (traceId.trim()) qs.set('traceId', traceId.trim());
    return this.http.get<readonly SystemAuditEntryDto[]>(this.url(`/api/admin/system/audit?${qs.toString()}`));
  }

  updateFeatureFlag(key: string, enabled: boolean, expectedVersion: number): Observable<FeatureFlagDto> {
    return this.http.patch<FeatureFlagDto>(this.url(`/api/admin/system/feature-flags/${encodeURIComponent(key)}`), {
      enabled,
      expectedVersion,
    });
  }
}
