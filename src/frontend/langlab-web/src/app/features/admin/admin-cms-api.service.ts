import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { PublicationStatusValue } from './courses/admin-courses-api.service';

export type LessonReviewStatusValue = 'Draft' | 'InReview' | 'Approved' | 'Rejected';

export interface LessonCmsDetailDto {
  readonly id: string;
  readonly moduleId: string;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly contentJson: string | null;
  readonly position: number;
  readonly status: PublicationStatusValue;
  readonly reviewStatus: LessonReviewStatusValue;
  readonly reviewComment: string | null;
  readonly submittedForReviewAtUtc: string | null;
  readonly reviewedBy: string | null;
  readonly reviewedAtUtc: string | null;
  readonly publishedRevisionId: string | null;
  readonly isDemoPreview: boolean;
  readonly version: number;
}

export interface LessonRevisionDto {
  readonly id: string;
  readonly lessonId: string;
  readonly targetLanguage: string;
  readonly revisionNumber: number;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly contentJson: string | null;
  readonly changeSummary: string | null;
  readonly isPublishedSnapshot: boolean;
  readonly createdBy: string | null;
  readonly createdAtUtc: string;
}

export interface SaveLessonBlocksRequest {
  readonly status?: PublicationStatusValue;
  readonly expectedVersion?: number;
  readonly title: string | null;
  readonly summary: string | null;
  readonly theoryText: string | null;
  readonly examplesText: string | null;
  readonly contentJson: string | null;
  readonly changeSummary: string | null;
  readonly isDemoPreview?: boolean | null;
}

export interface MediaAssetDto {
  readonly id: string;
  readonly publicUrl: string;
  readonly fileName: string;
  readonly mimeType: string;
  readonly sizeBytes: number;
  readonly sha256: string;
  readonly kind: 'Image' | 'Audio' | 'Document' | string;
  readonly altText: string | null;
  readonly language: string | null;
  readonly transcriptText: string | null;
  readonly subtitlesVtt: string | null;
  readonly scanStatus: string;
  readonly uploadedBy: string | null;
  readonly createdAtUtc: string;
}

export interface MediaAssetsPageDto {
  readonly items: readonly MediaAssetDto[];
  readonly totalCount: number;
  readonly page: number;
  readonly pageSize: number;
}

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

export interface ContentIssueReportDto {
  readonly id: string;
  readonly lessonId: string;
  readonly lessonTitle: string;
  readonly courseTitle: string;
  readonly targetLanguage: string;
  readonly reportedBy: string;
  readonly category: string;
  readonly description: string;
  readonly status: 'Open' | 'InProgress' | 'Resolved' | 'Dismissed' | string;
  readonly resolvedBy: string | null;
  readonly resolutionNote: string | null;
  readonly resolvedAtUtc: string | null;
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
export class AdminCmsApiService {
  private readonly http = inject(HttpClient);

  // Lesson CMS & Workflow
  reorderLessons(moduleId: string, orderedLessonIds: readonly string[]): Observable<readonly LessonCmsDetailDto[]> {
    return this.http.put<readonly LessonCmsDetailDto[]>(
      `/api/admin/modules/${encodeURIComponent(moduleId)}/lessons/reorder`,
      { orderedLessonIds },
    );
  }

  moveLesson(lessonId: string, targetModuleId: string, position?: number): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/move`,
      { targetModuleId, position: position ?? null },
    );
  }

  getLessonDetail(lessonId: string): Observable<LessonCmsDetailDto> {
    return this.http.get<LessonCmsDetailDto>(`/api/admin/lessons/${encodeURIComponent(lessonId)}`);
  }

  saveLessonBlocks(lessonId: string, request: SaveLessonBlocksRequest): Observable<LessonCmsDetailDto> {
    return this.http.put<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/blocks`,
      request,
    );
  }

  getLessonRevisions(lessonId: string): Observable<readonly LessonRevisionDto[]> {
    return this.http.get<readonly LessonRevisionDto[]>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/revisions`,
    );
  }

  restoreLessonRevision(lessonId: string, revisionId: string): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/revisions/${encodeURIComponent(revisionId)}/restore`,
      {},
    );
  }

  submitLessonForReview(lessonId: string): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/submit-review`,
      {},
    );
  }

  approveLessonReview(lessonId: string, comment: string | null = null): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/approve`,
      { comment },
    );
  }

  rejectLessonReview(lessonId: string, comment: string): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/reject`,
      { comment },
    );
  }

  publishLessonCms(lessonId: string): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/publish`,
      {},
    );
  }

  // Media Library
  queryMedia(query: { search?: string; kind?: string; language?: string; page?: number; pageSize?: number }): Observable<MediaAssetsPageDto> {
    let params = new HttpParams()
      .set('page', String(query.page ?? 1))
      .set('pageSize', String(query.pageSize ?? 24));
    if (query.search) params = params.set('search', query.search);
    if (query.kind && query.kind !== 'all') params = params.set('kind', query.kind);
    if (query.language && query.language !== 'all') params = params.set('language', query.language);
    return this.http.get<MediaAssetsPageDto>('/api/admin/media', { params });
  }

  uploadMedia(formData: FormData): Observable<MediaAssetDto> {
    return this.http.post<MediaAssetDto>('/api/admin/media', formData);
  }

  updateMediaMetadata(
    id: string,
    payload: { altText: string | null; language: string | null; transcriptText: string | null; subtitlesVtt: string | null },
  ): Observable<MediaAssetDto> {
    return this.http.patch<MediaAssetDto>(`/api/admin/media/${encodeURIComponent(id)}`, payload);
  }

  deleteMedia(id: string): Observable<void> {
    return this.http.delete<void>(`/api/admin/media/${encodeURIComponent(id)}`);
  }

  // Content Ops: Export, Import, Health & Reports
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

  // Student lesson issue report (#87 [H04])
  reportStudentLessonIssue(lessonId: string, category: string, description: string): Observable<ContentIssueReportDto> {
    return this.http.post<ContentIssueReportDto>(
      `/api/lessons/${encodeURIComponent(lessonId)}/reports`,
      { category, description },
    );
  }

  // CMS Course & Lesson Studio + AI Architect + Custom Block Templates
  extractStudioSource(file: File): Observable<ExtractSourceResponseDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http.post<ExtractSourceResponseDto>('/api/admin/cms/studio/extract-source', formData);
  }

  generateCourseBlueprint(payload: GenerateCourseBlueprintRequestDto): Observable<CourseBlueprintResponseDto> {
    return this.http.post<CourseBlueprintResponseDto>('/api/admin/cms/studio/generate-course-blueprint', payload);
  }

  commitCourseBlueprint(payload: CommitCourseBlueprintRequestDto): Observable<CommitCourseBlueprintResponseDto> {
    return this.http.post<CommitCourseBlueprintResponseDto>('/api/admin/cms/studio/commit-course-blueprint', payload);
  }

  generateLessonBlocks(payload: GenerateLessonBlocksRequestDto): Observable<GenerateLessonBlocksResponseDto> {
    return this.http.post<GenerateLessonBlocksResponseDto>('/api/admin/cms/studio/generate-lesson-blocks', payload);
  }

  listBlockTemplates(targetLanguage?: string): Observable<readonly CustomBlockTemplateDto[]> {
    let params = new HttpParams();
    if (targetLanguage) params = params.set('targetLanguage', targetLanguage);
    return this.http.get<readonly CustomBlockTemplateDto[]>('/api/admin/cms/block-templates', { params });
  }

  createBlockTemplate(payload: SaveCustomBlockTemplateRequestDto): Observable<CustomBlockTemplateDto> {
    return this.http.post<CustomBlockTemplateDto>('/api/admin/cms/block-templates', payload);
  }

  deleteBlockTemplate(id: string): Observable<void> {
    return this.http.delete<void>(`/api/admin/cms/block-templates/${encodeURIComponent(id)}`);
  }
}

export interface ExtractSourceResponseDto {
  readonly fileName: string;
  readonly sourceFormat: string;
  readonly unitCount: number;
  readonly unitLabel: string;
  readonly extractedText: string;
  readonly characterCount: number;
  readonly wasTruncated: boolean;
  readonly warnings: readonly string[];
}

export interface GenerateCourseBlueprintRequestDto {
  readonly sourceTitle: string;
  readonly sourceText: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly targetAudience: string;
  readonly pedagogicalStyle: string;
  readonly outlineOnly?: boolean;
  readonly desiredModulesCount: number;
  readonly lessonsPerModule: number;
  readonly additionalInstructions: string | null;
}

export interface BlueprintLessonDto {
  readonly title: string;
  readonly summary: string;
  readonly contentJson: string;
  readonly theoryText: string;
  readonly examplesText: string;
}

export interface BlueprintModuleDto {
  readonly title: string;
  readonly summary: string;
  readonly lessons: readonly BlueprintLessonDto[];
}

export interface CourseBlueprintResponseDto {
  readonly title: string;
  readonly slug: string;
  readonly summary: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly targetAudience: string;
  readonly pedagogicalStyle: string;
  readonly modules: readonly BlueprintModuleDto[];
  readonly providerName: string;
  readonly modelName: string;
  readonly inputTokens: number;
  readonly outputTokens: number;
}

export interface CommitCourseBlueprintRequestDto {
  readonly title: string;
  readonly slug: string | null;
  readonly summary: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly targetAudience: string | null;
  readonly pedagogicalStyle: string | null;
  readonly modules: readonly BlueprintModuleDto[];
}

export interface CommitCourseBlueprintResponseDto {
  readonly courseId: string;
  readonly slug: string;
  readonly title: string;
  readonly modulesCreated: number;
  readonly lessonsCreated: number;
}

export interface GenerateLessonBlocksRequestDto {
  readonly topicOrTitle: string;
  readonly sourceText: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly targetAudience: string;
  readonly pedagogicalStyle: string;
  readonly moduleTitle?: string;
  readonly lessonFocus?: string;
  readonly existingHandbookJson: string | null;
}

export interface GenerateLessonBlocksResponseDto {
  readonly title: string;
  readonly summary: string;
  readonly contentJson: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly providerName: string;
  readonly modelName: string;
}

export interface CustomBlockTemplateDto {
  readonly id: string;
  readonly name: string;
  readonly description: string;
  readonly category: string;
  readonly iconName: string;
  readonly targetLanguage: string | null;
  readonly blockJson: string;
  readonly createdAtUtc: string;
  readonly updatedAtUtc: string;
}

export interface SaveCustomBlockTemplateRequestDto {
  readonly name: string;
  readonly description: string | null;
  readonly category: string | null;
  readonly iconName: string | null;
  readonly targetLanguage: string | null;
  readonly blockJson: string;
}
