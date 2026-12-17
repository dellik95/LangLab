import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import type { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import type {
  RoleplayScenarioDto,
  RoleplaySessionDetailDto,
  RoleplaySessionSummaryDto,
  SendRoleplayMessageRequest,
  SendRoleplayMessageResponse,
  StartRoleplayRequest,
} from './ai.models';

@Service()
export class RoleplayApi {
  private readonly http = inject(HttpClient);


  listRoleplayScenarios(language: string, locale: string): Observable<readonly RoleplayScenarioDto[]> {
    const params = new HttpParams().set('language', language).set('locale', locale);
    return this.http.get<readonly RoleplayScenarioDto[]>(API_ROUTES.aiRoleplayScenarios, { params });
  }

  listRoleplaySessions(limit = 20): Observable<readonly RoleplaySessionSummaryDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly RoleplaySessionSummaryDto[]>(API_ROUTES.aiRoleplays, { params });
  }

  startRoleplaySession(request: StartRoleplayRequest): Observable<RoleplaySessionDetailDto> {
    return this.http.post<RoleplaySessionDetailDto>(API_ROUTES.aiRoleplays, request);
  }

  getRoleplaySession(sessionId: string): Observable<RoleplaySessionDetailDto> {
    return this.http.get<RoleplaySessionDetailDto>(`${API_ROUTES.aiRoleplays}/${encodeURIComponent(sessionId)}`);
  }

  sendRoleplayMessage(sessionId: string, request: SendRoleplayMessageRequest): Observable<SendRoleplayMessageResponse> {
    return this.http.post<SendRoleplayMessageResponse>(
      `${API_ROUTES.aiRoleplays}/${encodeURIComponent(sessionId)}/messages`,
      request,
    );
  }

  finishRoleplaySession(sessionId: string): Observable<RoleplaySessionDetailDto> {
    return this.http.post<RoleplaySessionDetailDto>(
      `${API_ROUTES.aiRoleplays}/${encodeURIComponent(sessionId)}/finish`,
      {},
    );
  }
}
