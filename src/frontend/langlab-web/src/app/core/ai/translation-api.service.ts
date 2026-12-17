import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import type { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import { HTTP_HEADERS } from '../constants/app.constants';
import type {
  TranslateTextRequest,
  TranslationHistoryItemDto,
  TranslationResultDto,
} from './ai.models';

@Service()
export class TranslationApi {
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
}
