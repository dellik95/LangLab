import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_ROUTES, HTTP_HEADERS } from '../constants/app.constants';
import {
  AiQuotaSummaryDto,
  AiReportDto,
  SubmitAiReportRequest,
  TranslateTextRequest,
  TranslationHistoryItemDto,
  TranslationResultDto,
} from './ai.models';

@Injectable({ providedIn: 'root' })
export class AiApiService {
  private readonly http = inject(HttpClient);

  translate(request: TranslateTextRequest): Observable<TranslationResultDto> {
    let headers = new HttpHeaders();
    if (request.requestId) {
      headers = headers.set(HTTP_HEADERS.idempotencyKey, request.requestId);
    }
    return this.http.post<TranslationResultDto>(API_ROUTES.aiTranslations, request, { headers });
  }

  getHistory(limit = 20): Observable<readonly TranslationHistoryItemDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly TranslationHistoryItemDto[]>(API_ROUTES.meTranslations, { params });
  }

  deleteHistoryItem(entryId: string): Observable<void> {
    return this.http.delete<void>(`${API_ROUTES.meTranslations}/${encodeURIComponent(entryId)}`);
  }

  getQuota(agentKey = 'translator'): Observable<AiQuotaSummaryDto> {
    const params = new HttpParams().set('agentKey', agentKey);
    return this.http.get<AiQuotaSummaryDto>(API_ROUTES.aiQuota, { params });
  }

  submitReport(request: SubmitAiReportRequest): Observable<AiReportDto> {
    return this.http.post<AiReportDto>(API_ROUTES.aiReports, request);
  }
}
