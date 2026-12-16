import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/api-routes';
import { DEFAULT_LOCALES } from '../constants/app.constants';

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

const DEFAULT_KNOWLEDGE_SEARCH_LIMIT = 5;

@Service()
export class KnowledgeApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  searchKnowledge(query: string, targetLanguage: string = DEFAULT_LOCALES.defaultTarget, topK = DEFAULT_KNOWLEDGE_SEARCH_LIMIT): Observable<readonly KnowledgeSearchHitDto[]> {
    const params = new HttpParams().set('query', query).set('targetLanguage', targetLanguage).set('topK', String(topK));
    return this.http.get<readonly KnowledgeSearchHitDto[]>(this.url(API_ROUTES.aiKnowledgeSearch), { params });
  }

  runExplainAndPractice(payload: {
    topicQuery: string;
    targetLanguage: string;
    instructionLocale: string;
    levelCode: string;
    exerciseCount?: number;
  }): Observable<ExplainAndPracticeWorkflowResponse> {
    return this.http.post<ExplainAndPracticeWorkflowResponse>(this.url(API_ROUTES.aiExplainAndPractice), payload);
  }

  getKnowledgeStats(): Observable<KnowledgeIndexStatsDto> {
    return this.http.get<KnowledgeIndexStatsDto>(this.url(API_ROUTES.adminKnowledgeStats));
  }

  reindexKnowledge(): Observable<{ indexedLessons: number; indexedChunks: number; archivedLessons: number }> {
    return this.http.post<{ indexedLessons: number; indexedChunks: number; archivedLessons: number }>(
      this.url(API_ROUTES.adminKnowledgeReindex),
      {},
    );
  }
}
