import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import type { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import type {
  AiQuotaSummaryDto,
  AiReportDto,
  SubmitAiReportRequest,
} from './ai.models';

@Service()
export class AiUsageApi {
  private readonly http = inject(HttpClient);


  getQuota(agentKey = 'translator'): Observable<AiQuotaSummaryDto> {
    const params = new HttpParams().set('agentKey', agentKey);
    return this.http.get<AiQuotaSummaryDto>(API_ROUTES.aiQuota, { params });
  }

  submitReport(request: SubmitAiReportRequest): Observable<AiReportDto> {
    return this.http.post<AiReportDto>(API_ROUTES.aiReports, request);
  }
}
