import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../../../core/api/api-config';
import { API_ROUTES } from '../../../core/constants/app.constants';
import { ScopedRoleAssignmentDto } from '../../../core/session/session.store';

export type UserStatusValue = 'Pending' | 'Active' | 'Blocked';
export type UserPlanValue = 'free' | 'premium' | 'team';

export interface AdminUserSummaryDto {
  readonly id: string;
  readonly email: string;
  readonly displayName: string;
  readonly role: string;
  readonly status: UserStatusValue;
  readonly activeTargetLanguage: string;
  readonly credentialsVersion: number;
  readonly createdAtUtc: string;
  readonly planCode?: UserPlanValue;
}

export interface PagedUsersDto {
  readonly items: readonly AdminUserSummaryDto[];
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly totalPages: number;
}

export interface AdminUsersQueryDto {
  readonly search: string | null;
  readonly status: UserStatusValue | null;
  readonly page: number;
  readonly pageSize: number;
}

export interface UpdateAdminUserDto {
  readonly role?: string;
  readonly status?: UserStatusValue;
  readonly expectedCredentialsVersion: number;
  readonly planCode?: UserPlanValue;
}

export interface AdminUserLanguageProfileDto {
  readonly targetLanguage: string;
  readonly levelScale: string;
  readonly levelCode: string | null;
  readonly onboardingStep: string;
  readonly dailyMinutes: number;
  readonly completedAtUtc: string | null;
}

export interface AdminUserSessionItemDto {
  readonly sessionId: string;
  readonly deviceSummary: string;
  readonly maskedIp: string | null;
  readonly createdAtUtc: string;
  readonly lastActiveAtUtc: string;
  readonly expiresAtUtc: string;
  readonly isRevoked: boolean;
}

export interface AuditLogEntryDto {
  readonly id: string;
  readonly actorId: string | null;
  readonly actorEmail: string | null;
  readonly targetId: string | null;
  readonly action: string;
  readonly oldValueJson: string | null;
  readonly newValueJson: string | null;
  readonly traceId: string;
  readonly createdAtUtc: string;
}

export interface PagedAuditLogsDto {
  readonly items: readonly AuditLogEntryDto[];
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly totalPages: number;
}

export interface AdminUserDetailDto {
  readonly id: string;
  readonly email: string;
  readonly displayName: string;
  readonly status: UserStatusValue;
  readonly planCode: string;
  readonly uiLocale: string;
  readonly activeTargetLanguage: string;
  readonly timezone: string;
  readonly credentialsVersion: number;
  readonly createdAtUtc: string;
  readonly emailConfirmedAtUtc: string | null;
  readonly scopedRoles: readonly ScopedRoleAssignmentDto[];
  readonly languageProfiles: readonly AdminUserLanguageProfileDto[];
  readonly activeSessions: readonly AdminUserSessionItemDto[];
  readonly recentAuditLogs: readonly AuditLogEntryDto[];
}

export interface RoleDefinitionDto {
  readonly isStaff: boolean;
  readonly edit: boolean;
  readonly review: boolean;
  readonly publish: boolean;
  readonly support: boolean;
  readonly admin: boolean;
  readonly id: string;
  readonly code: string;
  readonly name: string;
}

export interface AdminRoleAssignmentOverviewDto {
  readonly assignmentId: string;
  readonly userId: string;
  readonly userEmail: string;
  readonly displayName: string;
  readonly roleCode: string;
  readonly roleName: string;
  readonly scopeType: string;
  readonly scopeId: string | null;
  readonly grantedAtUtc: string;
}

export interface AdminRolesOverviewDto {
  readonly scopeTypes: readonly GrantScopedRoleRequest['scopeType'][];
  readonly roles: readonly RoleDefinitionDto[];
  readonly assignments: readonly AdminRoleAssignmentOverviewDto[];
}

export interface GrantScopedRoleRequest {
  readonly roleCode: string;
  readonly scopeType: 'Global' | 'Language' | 'Course';
  readonly scopeId?: string | null;
}

@Service()
export class AdminUsersApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  queryUsers(query: AdminUsersQueryDto): Observable<PagedUsersDto> {
    return this.http.query<PagedUsersDto>(
      buildApiUrl(this.apiBaseUrl, API_ROUTES.adminUsers),
      query,
    );
  }

  getUserDetail(id: string): Observable<AdminUserDetailDto> {
    return this.http.get<AdminUserDetailDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminUsers}/${encodeURIComponent(id)}`),
    );
  }

  updateUser(id: string, payload: UpdateAdminUserDto): Observable<AdminUserSummaryDto> {
    return this.http.patch<AdminUserSummaryDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminUsers}/${encodeURIComponent(id)}`),
      payload,
    );
  }

  revokeUserSessions(id: string): Observable<{ readonly revokedCount: number }> {
    return this.http.post<{ readonly revokedCount: number }>(
      buildApiUrl(
        this.apiBaseUrl,
        `${API_ROUTES.adminUsers}/${encodeURIComponent(id)}/revoke-sessions`,
      ),
      {},
    );
  }

  getAuditLogs(filters?: {
    action?: string | null;
    targetUserId?: string | null;
    page?: number;
    pageSize?: number;
  }): Observable<PagedAuditLogsDto> {
    let params = new HttpParams();
    if (filters?.action) params = params.set('action', filters.action);
    if (filters?.targetUserId) params = params.set('targetUserId', filters.targetUserId);
    if (filters?.page) params = params.set('page', String(filters.page));
    if (filters?.pageSize) params = params.set('pageSize', String(filters.pageSize));
    return this.http.get<PagedAuditLogsDto>(
      buildApiUrl(this.apiBaseUrl, API_ROUTES.adminAuditLogs),
      { params },
    );
  }

  getRolesOverview(roleCode?: string | null): Observable<AdminRolesOverviewDto> {
    let params = new HttpParams();
    if (roleCode) params = params.set('roleCode', roleCode);
    return this.http.get<AdminRolesOverviewDto>(
      buildApiUrl(this.apiBaseUrl, API_ROUTES.adminRoles),
      { params },
    );
  }

  grantScopedRole(
    userId: string,
    request: GrantScopedRoleRequest,
  ): Observable<ScopedRoleAssignmentDto> {
    return this.http.post<ScopedRoleAssignmentDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminUsers}/${encodeURIComponent(userId)}/roles`),
      request,
    );
  }

  revokeScopedRole(userId: string, assignmentId: string): Observable<void> {
    return this.http.delete<void>(
      buildApiUrl(
        this.apiBaseUrl,
        `${API_ROUTES.adminUsers}/${encodeURIComponent(userId)}/roles/${encodeURIComponent(assignmentId)}`,
      ),
    );
  }
}
