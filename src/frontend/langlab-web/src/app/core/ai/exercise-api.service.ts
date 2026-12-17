import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import type { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import { HTTP_HEADERS } from '../constants/app.constants';
import type {
  ExerciseSetDetailDto,
  ExerciseSetSummaryDto,
  GenerateExerciseSetRequest,
  StartExerciseSetResponse,
} from './ai.models';

@Service()
export class ExerciseGeneratorApi {
  private readonly http = inject(HttpClient);


  listExerciseSets(limit = 20): Observable<readonly ExerciseSetSummaryDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly ExerciseSetSummaryDto[]>(API_ROUTES.aiExerciseSets, { params });
  }

  generateExerciseSet(request: GenerateExerciseSetRequest): Observable<ExerciseSetDetailDto> {
    let headers = new HttpHeaders();
    if (request.requestId) {
      headers = headers.set(HTTP_HEADERS.idempotencyKey, request.requestId);
    }
    return this.http.post<ExerciseSetDetailDto>(API_ROUTES.aiExerciseSets, request, { headers });
  }

  getExerciseSet(jobId: string): Observable<ExerciseSetDetailDto> {
    return this.http.get<ExerciseSetDetailDto>(`${API_ROUTES.aiExerciseSets}/${encodeURIComponent(jobId)}`);
  }

  startExerciseSetSession(jobId: string, startRequestKey: string): Observable<StartExerciseSetResponse> {
    const headers = new HttpHeaders().set(HTTP_HEADERS.idempotencyKey, startRequestKey);
    return this.http.post<StartExerciseSetResponse>(
      `${API_ROUTES.aiExerciseSets}/${encodeURIComponent(jobId)}/start`,
      { startRequestKey },
      { headers },
    );
  }

  submitExerciseSetForReview(jobId: string): Observable<ExerciseSetDetailDto> {
    return this.http.post<ExerciseSetDetailDto>(
      `${API_ROUTES.aiExerciseSets}/${encodeURIComponent(jobId)}/submit-review`,
      {},
    );
  }
}
