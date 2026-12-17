import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import type { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import type {
  GenerateStudyPlanRequest,
  StudyPlanItemDto,
  StudyPlansOverviewDto,
} from './ai.models';

@Service()
export class StudyPlanApi {
  private readonly http = inject(HttpClient);


  getCurrentStudyPlan(language: string): Observable<StudyPlansOverviewDto> {
    const params = new HttpParams().set('language', language);
    return this.http.get<StudyPlansOverviewDto>(`${API_ROUTES.meStudyPlans}/current`, { params });
  }

  generateStudyPlan(request: GenerateStudyPlanRequest): Observable<StudyPlansOverviewDto> {
    return this.http.post<StudyPlansOverviewDto>(`${API_ROUTES.meStudyPlans}/generate`, request);
  }

  acceptStudyPlan(planId: string): Observable<StudyPlansOverviewDto> {
    return this.http.post<StudyPlansOverviewDto>(
      `${API_ROUTES.meStudyPlans}/${encodeURIComponent(planId)}/accept`,
      {},
    );
  }

  toggleStudyPlanItem(itemId: string): Observable<StudyPlanItemDto> {
    return this.http.post<StudyPlanItemDto>(
      `${API_ROUTES.meStudyPlans}/items/${encodeURIComponent(itemId)}/toggle`,
      {},
    );
  }
}
