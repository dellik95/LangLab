import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import type { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import { HTTP_HEADERS } from '../constants/app.constants';
import type {
  AiConversationDetailDto,
  AiConversationSummaryDto,
  CreateAiConversationRequest,
  SendTutorMessageRequest,
  SendTutorMessageResponse,
} from './ai.models';

@Service()
export class TutorApi {
  private readonly http = inject(HttpClient);


  listConversations(limit = 25): Observable<readonly AiConversationSummaryDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly AiConversationSummaryDto[]>(API_ROUTES.aiConversations, { params });
  }

  createConversation(request: CreateAiConversationRequest): Observable<AiConversationSummaryDto> {
    return this.http.post<AiConversationSummaryDto>(API_ROUTES.aiConversations, request);
  }

  getConversationMessages(conversationId: string): Observable<AiConversationDetailDto> {
    return this.http.get<AiConversationDetailDto>(
      `${API_ROUTES.aiConversations}/${encodeURIComponent(conversationId)}/messages`,
    );
  }

  sendTutorMessage(conversationId: string, request: SendTutorMessageRequest): Observable<SendTutorMessageResponse> {
    const headers = new HttpHeaders().set(HTTP_HEADERS.idempotencyKey, request.clientMessageId);
    return this.http.post<SendTutorMessageResponse>(
      `${API_ROUTES.aiConversations}/${encodeURIComponent(conversationId)}/messages`,
      request,
      { headers },
    );
  }

  deleteConversation(conversationId: string): Observable<void> {
    return this.http.delete<void>(`${API_ROUTES.aiConversations}/${encodeURIComponent(conversationId)}`);
  }
}
