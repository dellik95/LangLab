import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import type { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import type {
  EvaluatePlacementRequest,
  PlacementEvaluationResultDto,
  PlacementTestDto,
} from './ai.models';

@Service()
export class PlacementApi {
  private readonly http = inject(HttpClient);


  getPlacementTest(targetLanguage: string, instructionLocale: string): Observable<PlacementTestDto> {
    const params = new HttpParams()
      .set('targetLanguage', targetLanguage)
      .set('instructionLocale', instructionLocale);
    return this.http.get<PlacementTestDto>(API_ROUTES.aiPlacementTest, { params });
  }

  evaluatePlacementTest(request: EvaluatePlacementRequest): Observable<PlacementEvaluationResultDto> {
    return this.http.post<PlacementEvaluationResultDto>(`${API_ROUTES.aiPlacementTest}/evaluate`, request);
  }
}
