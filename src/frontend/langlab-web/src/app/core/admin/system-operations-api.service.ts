import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/app.constants';

export type DependencyStatus =
  | 'Healthy' | 'Degraded' | 'Unavailable'
  | 'Disabled' | 'Unconfigured' | 'Configured';

export interface DependencyHealthDto {
  readonly name: string;
  readonly status: DependencyStatus;
  readonly latencyMs: number;
  readonly detail: string;
}

export interface SystemHealthSnapshotDto {
  readonly overallStatus: string;
  readonly checkedAtUtc: string;
  readonly dependencies: readonly DependencyHealthDto[];
}

export interface SystemStorageSnapshotDto {
  readonly checkedAtUtc: string;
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

const DEFAULT_JOB_LIMIT = 30;
const DEFAULT_AUDIT_LIMIT = 50;

@Service()
export class SystemOperationsApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  getSystemHealth(): Observable<SystemHealthSnapshotDto> {
    return this.http.get<SystemHealthSnapshotDto>(this.url(API_ROUTES.adminSystemHealth));
  }

  getSystemStorage(): Observable<SystemStorageSnapshotDto> {
    return this.http.get<SystemStorageSnapshotDto>(this.url(API_ROUTES.adminSystemStorage));
  }

  listSystemJobs(limit = DEFAULT_JOB_LIMIT): Observable<readonly SystemJobRunDto[]> {
    return this.http.get<readonly SystemJobRunDto[]>(this.url(`${API_ROUTES.adminSystemJobs}?limit=${limit}`));
  }

  retrySystemJob(id: string): Observable<RetryJobResultDto> {
    return this.http.post<RetryJobResultDto>(this.url(`${API_ROUTES.adminSystemJobs}/${encodeURIComponent(id)}/retry`), {});
  }

  listSystemSettings(): Observable<readonly SystemSettingDto[]> {
    return this.http.get<readonly SystemSettingDto[]>(this.url(API_ROUTES.adminSystemSettings));
  }

  updateSystemSetting(key: string, value: string, expectedVersion: number): Observable<SystemSettingDto> {
    return this.http.patch<SystemSettingDto>(this.url(`${API_ROUTES.adminSystemSettings}/${encodeURIComponent(key)}`), {
      value,
      expectedVersion,
    });
  }

  listFeatureFlags(): Observable<readonly FeatureFlagDto[]> {
    return this.http.get<readonly FeatureFlagDto[]>(this.url(API_ROUTES.adminFeatureFlags));
  }

  listSystemAudit(traceId = '', limit = DEFAULT_AUDIT_LIMIT): Observable<readonly SystemAuditEntryDto[]> {
    const qs = new URLSearchParams({ limit: String(limit) });
    if (traceId.trim()) qs.set('traceId', traceId.trim());
    return this.http.get<readonly SystemAuditEntryDto[]>(this.url(`${API_ROUTES.adminSystemAudit}?${qs.toString()}`));
  }

  updateFeatureFlag(key: string, enabled: boolean, expectedVersion: number): Observable<FeatureFlagDto> {
    return this.http.patch<FeatureFlagDto>(this.url(`${API_ROUTES.adminFeatureFlags}/${encodeURIComponent(key)}`), {
      enabled,
      expectedVersion,
    });
  }
}
