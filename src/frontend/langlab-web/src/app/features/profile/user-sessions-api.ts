import { HttpClient, httpResource } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { injectApiUrl } from '../../core/api/api-config';
import { API_ROUTES } from '../../core/constants/api-routes';

export interface UserSessionItem {
  readonly sessionId: string;
  readonly familyId: string;
  readonly deviceSummary: string;
  readonly maskedIp: string | null;
  readonly createdAtUtc: string;
  readonly lastActiveAtUtc: string;
  readonly expiresAtUtc: string;
  readonly isCurrent: boolean;
}

@Service()
export class UserSessionsApi {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl()(API_ROUTES.meSessions);

  listResource() {
    return httpResource<readonly UserSessionItem[]>(() => this.url, { defaultValue: [] });
  }

  revoke(id: string) {
    return this.http.delete<void>(this.url + '/' + encodeURIComponent(id));
  }

  revokeOthers() {
    return this.http.post<void>(this.url + '/revoke-all', { revokeCurrentToo: false });
  }
}
