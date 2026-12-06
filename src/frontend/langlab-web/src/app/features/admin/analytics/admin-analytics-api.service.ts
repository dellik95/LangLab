import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../../../core/api/api-config';
import { API_ROUTES } from '../../../core/constants/app.constants';

export interface AnalyticsKpiDto {
  readonly key: string;
  readonly value: number;
  readonly previousValue: number;
  readonly deltaPercent: number | null;
}

export interface DailySeriesPointDto {
  readonly date: string;
  readonly registrations: number;
  readonly activeLearners: number;
  readonly completedLessons: number;
  readonly completedPractice: number;
}

export interface CefrCohortDto {
  readonly levelCode: string;
  readonly count: number | null;
  readonly suppressed: boolean;
  readonly sharePercent: number | null;
}

export interface TopCourseAnalyticsDto {
  readonly courseId: string;
  readonly slug: string;
  readonly title: string;
  readonly targetLanguage: string;
  readonly levelCode: string;
  readonly enrollments: number;
  readonly completedLessonsCount: number;
  readonly publishedLessonsCount: number;
  readonly completionRatePercent: number;
}

export interface AiAgentUsageSummaryDto {
  readonly agentKey: string;
  readonly requests: number;
  readonly totalTokens: number;
  readonly estimatedCostUsd: number;
  readonly averageLatencyMs: number;
}

export interface AdminAnalyticsOverviewDto {
  readonly period: string;
  readonly periodDays: number;
  readonly targetLanguage: string;
  readonly suppressionThreshold: number;
  readonly generatedAtUtc: string;
  readonly kpis: readonly AnalyticsKpiDto[];
  readonly dailySeries: readonly DailySeriesPointDto[];
  readonly cefrDistribution: readonly CefrCohortDto[];
  readonly topCourses: readonly TopCourseAnalyticsDto[];
  readonly aiByAgent: readonly AiAgentUsageSummaryDto[];
}

@Service()
export class AdminAnalyticsApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  getOverview(period = '30d', targetLanguage = 'all'): Observable<AdminAnalyticsOverviewDto> {
    const params = new HttpParams()
      .set('period', period)
      .set('targetLanguage', targetLanguage);
    return this.http.get<AdminAnalyticsOverviewDto>(
      buildApiUrl(this.apiBaseUrl, API_ROUTES.adminAnalyticsOverview),
      { params },
    );
  }
}
