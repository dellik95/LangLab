import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import type { ContentIssueReportDto } from '../../../core/content/lesson-reports-api.service';

export interface ContentImportDiffItemDto {
  readonly entityType: string;
  readonly key: string;
  readonly action: string;
  readonly details: string;
}

export interface ContentImportResultDto {
  readonly jobId: string;
  readonly dryRun: boolean;
  readonly status: string;
  readonly targetLanguage: string;
  readonly courseSlug: string;
  readonly modulesToCreate: number;
  readonly modulesToUpdate: number;
  readonly lessonsToCreate: number;
  readonly lessonsToUpdate: number;
  readonly diffItems: readonly ContentImportDiffItemDto[];
  readonly warnings: readonly string[];
  readonly errors: readonly string[];
  readonly createdAtUtc: string;
}

export interface ContentImportJobDto {
  readonly id: string;
  readonly kind: string;
  readonly adapterName: string;
  readonly targetLanguage: string;
  readonly status: string;
  readonly dryRun: boolean;
  readonly summaryReportJson: string;
  readonly errorLogJson: string | null;
  readonly executedBy: string | null;
  readonly createdAtUtc: string;
}

export interface ContentIssueReportsPageDto {
  readonly items: readonly ContentIssueReportDto[];
  readonly totalCount: number;
  readonly page: number;
  readonly pageSize: number;
}

export interface ContentHealthIssueItemDto {
  readonly lessonId: string;
  readonly courseId: string;
  readonly courseTitle: string;
  readonly lessonTitle: string;
  readonly targetLanguage: string;
  readonly missingFields: readonly string[];
}

export interface ContentHealthSummaryDto {
  readonly targetLanguage: string | null;
  readonly totalCourses: number;
  readonly totalLessons: number;
  readonly draftLessons: number;
  readonly inReviewLessons: number;
  readonly approvedLessons: number;
  readonly publishedLessons: number;
  readonly lessonsWithHandbookBlocks: number;
  readonly lessonsMissingContent: number;
  readonly openIssueReports: number;
  readonly mediaAssetsMissingAltOrTranscript: number;
  readonly attentionItems: readonly ContentHealthIssueItemDto[];
}

@Service()
export class ContentOperationsApiService {
  private readonly http = inject(HttpClient);

  exportCourse(courseId: string): Observable<unknown> {
    return this.http.get<unknown>(`/api/admin/content/courses/${encodeURIComponent(courseId)}/export`);
  }

  importCoursePackage(packageJson: string, dryRun: boolean): Observable<ContentImportResultDto> {
    return this.http.post<ContentImportResultDto>('/api/admin/content/import', { packageJson, dryRun });
  }

  listImportJobs(limit = 20): Observable<readonly ContentImportJobDto[]> {
    return this.http.get<readonly ContentImportJobDto[]>('/api/admin/content/import-jobs', {
      params: { limit: String(limit) },
    });
  }

  getContentHealth(targetLanguage = 'all'): Observable<ContentHealthSummaryDto> {
    let params = new HttpParams();
    if (targetLanguage && targetLanguage !== 'all') params = params.set('targetLanguage', targetLanguage);
    return this.http.get<ContentHealthSummaryDto>('/api/admin/content/health', { params });
  }

  queryContentReports(query: { status?: string; targetLanguage?: string; page?: number; pageSize?: number }): Observable<ContentIssueReportsPageDto> {
    let params = new HttpParams()
      .set('page', String(query.page ?? 1))
      .set('pageSize', String(query.pageSize ?? 25));
    if (query.status && query.status !== 'all') params = params.set('status', query.status);
    if (query.targetLanguage && query.targetLanguage !== 'all') params = params.set('targetLanguage', query.targetLanguage);
    return this.http.get<ContentIssueReportsPageDto>('/api/admin/content/reports', { params });
  }

  updateContentReportStatus(reportId: string, status: string, resolutionNote: string | null): Observable<ContentIssueReportDto> {
    return this.http.patch<ContentIssueReportDto>(
      `/api/admin/content/reports/${encodeURIComponent(reportId)}`,
      { status, resolutionNote },
    );
  }
}
