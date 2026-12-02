import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/app.constants';
import {
  CompleteLessonRequest,
  DashboardDto,
  LessonCompletionResultDto,
  LessonPositionResultDto,
  RecordLessonPositionRequest,
  RewardsSummaryDto,
  StudentProgressOverviewDto,
} from './progress.models';

@Injectable({ providedIn: 'root' })
export class ProgressApiService {
  private readonly http = inject(HttpClient);

  getDashboard(language?: string): Observable<DashboardDto> {
    let params = new HttpParams();
    if (language) {
      params = params.set('language', language);
    }
    return this.http.get<DashboardDto>(API_ROUTES.meDashboard, { params });
  }

  getProgressOverview(periodDays = 7, language?: string): Observable<StudentProgressOverviewDto> {
    let params = new HttpParams().set('period', String(periodDays));
    if (language) {
      params = params.set('language', language);
    }
    return this.http.get<StudentProgressOverviewDto>(API_ROUTES.meProgress, { params });
  }

  getRewardsSummary(language?: string): Observable<RewardsSummaryDto> {
    let params = new HttpParams();
    if (language) {
      params = params.set('language', language);
    }
    return this.http.get<RewardsSummaryDto>(API_ROUTES.meRewardsSummary, { params });
  }

  recordLessonPosition(
    lessonId: string,
    request: RecordLessonPositionRequest,
  ): Observable<LessonPositionResultDto> {
    return this.http.patch<LessonPositionResultDto>(
      `${API_ROUTES.meLessons}/${encodeURIComponent(lessonId)}/position`,
      request,
    );
  }

  completeLesson(
    lessonId: string,
    request: CompleteLessonRequest = {},
  ): Observable<LessonCompletionResultDto> {
    return this.http.post<LessonCompletionResultDto>(
      `${API_ROUTES.meLessons}/${encodeURIComponent(lessonId)}/complete`,
      request,
    );
  }
}
