import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../../../core/api/api-config';
import { API_ROUTES } from '../../../core/constants/app.constants';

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

  updateUser(id: string, payload: UpdateAdminUserDto): Observable<AdminUserSummaryDto> {
    return this.http.patch<AdminUserSummaryDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminUsers}/${id}`),
      payload,
    );
  }
}
