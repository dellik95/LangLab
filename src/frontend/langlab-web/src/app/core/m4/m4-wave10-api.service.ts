import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';

export interface ContentCategoryDto {
  readonly id: string;
  readonly slug: string;
  readonly name: string;
  readonly description: string;
  readonly displayOrder: number;
  readonly courseCount: number;
}

export interface ContentTagDto {
  readonly id: string;
  readonly slug: string;
  readonly name: string;
  readonly usageCount: number;
}

export interface CourseTaxonomySummaryDto {
  readonly courseId: string;
  readonly title: string;
  readonly summary: string;
  readonly targetLanguage: string;
  readonly status: string;
  readonly categoryId: string | null;
  readonly categorySlug: string | null;
  readonly categoryName: string | null;
  readonly tags: readonly ContentTagDto[];
}

export interface TranslationFieldPairDto {
  readonly entityType: string;
  readonly entityId: string;
  readonly field: string;
  readonly baseLocale: string;
  readonly baseValue: string;
  readonly targetLocale: string;
  readonly translatedValue: string;
  readonly effectiveValue: string;
  readonly usingFallback: boolean;
}

export interface KnowledgeSearchHitDto {
  readonly chunkId: string;
  readonly courseId: string;
  readonly lessonId: string;
  readonly revisionId: string | null;
  readonly targetLanguage: string;
  readonly levelCode: string;
  readonly title: string;
  readonly excerpt: string;
  readonly score: number;
}

export interface KnowledgeIndexStatsDto {
  readonly totalActiveChunks: number;
  readonly totalInactiveChunks: number;
  readonly distinctLessons: number;
  readonly lastIndexedAtUtc: string | null;
}

export interface WorkflowStepStatusDto {
  readonly stepNumber: number;
  readonly agentKey: string;
  readonly status: string;
  readonly tokensUsed: number;
  readonly errorMessage: string | null;
}

export interface ExplainAndPracticeWorkflowResponse {
  readonly workflowRunId: string;
  readonly traceId: string;
  readonly status: string;
  readonly totalTokensUsed: number;
  readonly budgetLimitTokens: number;
  readonly citedSources: readonly KnowledgeSearchHitDto[];
  readonly explanationReply: string;
  readonly detailedExplanation: string;
  readonly generatedExercisesJob: {
    readonly job: { readonly id: string; readonly topic: string; readonly exerciseType: string };
    readonly exercises: readonly { readonly id: string; readonly prompt: string }[];
  } | null;
  readonly steps: readonly WorkflowStepStatusDto[];
  readonly partialFailureNotice: string | null;
}

@Service()
export class M4Wave10ApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  private url(path: string): string {
    return buildApiUrl(this.apiBaseUrl, path);
  }

  // Taxonomy & Localization (#85 [H02])
  listCategories(): Observable<readonly ContentCategoryDto[]> {
    return this.http.get<readonly ContentCategoryDto[]>(this.url('/api/admin/content/categories'));
  }

  createCategory(payload: { name: string; slug?: string | null; description?: string | null; displayOrder?: number }): Observable<ContentCategoryDto> {
    return this.http.post<ContentCategoryDto>(this.url('/api/admin/content/categories'), payload);
  }

  deleteCategory(id: string): Observable<void> {
    return this.http.delete<void>(this.url(`/api/admin/content/categories/${encodeURIComponent(id)}`));
  }

  listTags(): Observable<readonly ContentTagDto[]> {
    return this.http.get<readonly ContentTagDto[]>(this.url('/api/admin/content/tags'));
  }

  createTag(payload: { name: string; slug?: string | null }): Observable<ContentTagDto> {
    return this.http.post<ContentTagDto>(this.url('/api/admin/content/tags'), payload);
  }

  deleteTag(id: string): Observable<void> {
    return this.http.delete<void>(this.url(`/api/admin/content/tags/${encodeURIComponent(id)}`));
  }

  assignTag(entityType: string, entityId: string, tagId: string): Observable<readonly ContentTagDto[]> {
    return this.http.post<readonly ContentTagDto[]>(this.url('/api/admin/content/tags/assign'), { entityType, entityId, tagId });
  }

  removeTagAssignment(entityType: string, entityId: string, tagId: string): Observable<readonly ContentTagDto[]> {
    const params = new HttpParams().set('entityType', entityType).set('entityId', entityId).set('tagId', tagId);
    return this.http.delete<readonly ContentTagDto[]>(this.url('/api/admin/content/tags/assign'), { params });
  }

  assignCourseCategory(courseId: string, categoryId: string | null): Observable<void> {
    return this.http.patch<void>(this.url('/api/admin/content/courses/category'), { courseId, categoryId });
  }

  listTaxonomyCourses(category?: string, tag?: string, locale?: string): Observable<readonly CourseTaxonomySummaryDto[]> {
    let params = new HttpParams();
    if (category) params = params.set('category', category);
    if (tag) params = params.set('tag', tag);
    if (locale) params = params.set('locale', locale);
    return this.http.get<readonly CourseTaxonomySummaryDto[]>(this.url('/api/admin/content/taxonomy-courses'), { params });
  }

  getTranslations(locale: string, courseId?: string): Observable<readonly TranslationFieldPairDto[]> {
    let params = new HttpParams().set('locale', locale);
    if (courseId) params = params.set('courseId', courseId);
    return this.http.get<readonly TranslationFieldPairDto[]>(this.url('/api/admin/content/translations'), { params });
  }

  upsertTranslation(payload: { entityType: string; entityId: string; field: string; locale: string; value: string }): Observable<TranslationFieldPairDto> {
    return this.http.patch<TranslationFieldPairDto>(this.url('/api/admin/content/translations'), payload);
  }

  // AI RAG & Multi-Step Workflow (#56 [X07])
  searchKnowledge(query: string, targetLanguage = 'es', topK = 5): Observable<readonly KnowledgeSearchHitDto[]> {
    const params = new HttpParams().set('query', query).set('targetLanguage', targetLanguage).set('topK', String(topK));
    return this.http.get<readonly KnowledgeSearchHitDto[]>(this.url('/api/ai/knowledge/search'), { params });
  }

  runExplainAndPractice(payload: {
    topicQuery: string;
    targetLanguage: string;
    instructionLocale: string;
    levelCode: string;
    exerciseCount?: number;
  }): Observable<ExplainAndPracticeWorkflowResponse> {
    return this.http.post<ExplainAndPracticeWorkflowResponse>(this.url('/api/ai/workflows/explain-and-practice'), payload);
  }

  getKnowledgeStats(): Observable<KnowledgeIndexStatsDto> {
    return this.http.get<KnowledgeIndexStatsDto>(this.url('/api/admin/ai/knowledge/stats'));
  }

  reindexKnowledge(): Observable<{ indexedLessons: number; indexedChunks: number; archivedLessons: number }> {
    return this.http.post<{ indexedLessons: number; indexedChunks: number; archivedLessons: number }>(
      this.url('/api/admin/ai/knowledge/reindex'),
      {},
    );
  }
}
