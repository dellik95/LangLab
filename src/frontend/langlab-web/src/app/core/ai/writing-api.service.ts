import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import type { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import type {
  CreateWritingReviewRequest,
  WritingReviewDto,
  WritingReviewSummaryDto,
} from './ai.models';

@Service()
export class WritingApi {
  private readonly http = inject(HttpClient);


  listWritingReviews(limit = 20): Observable<readonly WritingReviewSummaryDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly WritingReviewSummaryDto[]>(API_ROUTES.aiWritingReviews, { params });
  }

  createWritingReview(request: CreateWritingReviewRequest): Observable<WritingReviewDto> {
    return this.http.post<WritingReviewDto>(API_ROUTES.aiWritingReviews, request);
  }

  getWritingReview(reviewId: string): Observable<WritingReviewDto> {
    return this.http.get<WritingReviewDto>(`${API_ROUTES.aiWritingReviews}/${encodeURIComponent(reviewId)}`);
  }
}
