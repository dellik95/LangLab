import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import type {
  AdminAgentDetailDto,
  AdminAgentEvalRunDto,
  AdminAgentVersionDto,
  AdminAiAgentSummaryDto,
  AdminAiExecutionLogsPageDto,
  AdminAiModelActionResultDto,
  AdminAiRuntimeDto,
  AdminAiSafetyReportDto,
  AdminAiSafetyReportsPageDto,
  AdminAiUsageSummaryDto,
  CreateAgentVersionRequest,
  CreateAzureDeploymentRequest,
  PlaygroundRunRequest,
  PlaygroundRunResultDto,
  PullOllamaModelRequest,
  SetDefaultAiModelRequest,
  StoredTranslation,
  TranslationPolicyRevision,
  TranslationRoutePreview,
  TranslationRules,
  TranslationSettings,
  TranslationUsage,
} from './admin-ai.models';

export * from './admin-ai.models';

@Service()
export class AdminAiApiService {
  private readonly http = inject(HttpClient);
  private readonly translations = '/api/admin/ai/translations';

  translationRules() {
    return this.http.get<TranslationRules>(this.translations + '/options');
  }
  translationProviders() {
    return this.http.get<TranslationSettings[]>(this.translations + '/providers');
  }
  translationUsage() {
    return this.http.get<TranslationUsage[]>(this.translations + '/usage');
  }
  saveTranslationProvider(settings: TranslationSettings, original: TranslationSettings) {
    return this.http.put<void>(this.translations + '/providers/' + settings.name, {
      ...settings,
      original,
    });
  }
  testTranslationProvider(name: string) {
    return this.http.post(this.translations + '/providers/' + name + '/test', {});
  }
  translationProviderHistory(name: string) {
    return this.http.get<TranslationPolicyRevision[]>(
      this.translations + '/providers/' + encodeURIComponent(name) + '/history',
    );
  }
  rollbackTranslationProvider(name: string, policyRevision: string, targetRevision: string) {
    return this.http.post<void>(
      this.translations + '/providers/' + encodeURIComponent(name) + '/rollback',
      { policyRevision, targetRevision },
    );
  }
  previewTranslationRoute(input: {
    sourceLanguage: string;
    targetLanguage: string;
    operation: 'plain' | 'contextual' | 'explain';
    instructionLocale?: string;
    isGuest?: boolean;
  }) {
    return this.http.post<TranslationRoutePreview>(this.translations + '/route-preview', input);
  }
  listTranslations(params: Record<string, string | number>) {
    return this.http.post<{ items: StoredTranslation[]; count: number }>(
      this.translations + '/search',
      params,
    );
  }
  changeTranslation(
    row: StoredTranslation,
    action: 'edit' | 'regenerate' | 'invalidate',
    text: string,
    provider: string,
  ) {
    return this.http.post<void>(this.translations + '/' + row.id + '/' + action, {
      revision: row.revision,
      text,
      provider: provider || null,
    });
  }
  translationHistory(id: string) {
    return this.http.get<{ at: string; text: string }[]>(this.translations + '/' + id + '/history');
  }
  addStandardTranslation(input: Record<string, string>) {
    return this.http.post(this.translations + '/standard', input);
  }

  listAgents(): Observable<readonly AdminAiAgentSummaryDto[]> {
    return this.http.get<readonly AdminAiAgentSummaryDto[]>('/api/admin/ai/agents');
  }

  getRuntimeConfig(): Observable<AdminAiRuntimeDto> {
    return this.http.get<AdminAiRuntimeDto>('/api/admin/ai/runtime');
  }

  pullOllamaModel(request: PullOllamaModelRequest): Observable<AdminAiModelActionResultDto> {
    return this.http.post<AdminAiModelActionResultDto>('/api/admin/ai/models/ollama/pull', request);
  }

  deleteOllamaModel(model: string): Observable<AdminAiModelActionResultDto> {
    return this.http.delete<AdminAiModelActionResultDto>(
      `/api/admin/ai/models/ollama/${encodeURIComponent(model)}`,
    );
  }

  createAzureDeployment(
    request: CreateAzureDeploymentRequest,
  ): Observable<AdminAiModelActionResultDto> {
    return this.http.post<AdminAiModelActionResultDto>(
      '/api/admin/ai/models/azure/deployments',
      request,
    );
  }

  setDefaultAiModel(request: SetDefaultAiModelRequest): Observable<AdminAiRuntimeDto> {
    return this.http.put<AdminAiRuntimeDto>('/api/admin/ai/runtime/default-model', request);
  }

  getAgentDetail(agentKey: string): Observable<AdminAgentDetailDto> {
    return this.http.get<AdminAgentDetailDto>(
      `/api/admin/ai/agents/${encodeURIComponent(agentKey)}`,
    );
  }

  createVersion(
    agentKey: string,
    request: CreateAgentVersionRequest,
  ): Observable<AdminAgentVersionDto> {
    return this.http.post<AdminAgentVersionDto>(
      `/api/admin/ai/agents/${encodeURIComponent(agentKey)}/versions`,
      request,
    );
  }

  updateDraftVersion(
    agentKey: string,
    versionId: string,
    request: CreateAgentVersionRequest,
  ): Observable<AdminAgentVersionDto> {
    return this.http.put<AdminAgentVersionDto>(
      `/api/admin/ai/agents/${encodeURIComponent(agentKey)}/versions/${encodeURIComponent(versionId)}`,
      request,
    );
  }

  toggleAgent(agentKey: string, isEnabled: boolean): Observable<AdminAiAgentSummaryDto> {
    return this.http.patch<AdminAiAgentSummaryDto>(
      `/api/admin/ai/agents/${encodeURIComponent(agentKey)}/toggle`,
      { isEnabled },
    );
  }

  evaluateVersion(
    agentKey: string,
    versionId: string,
    targetLanguage: string,
    threshold?: number,
  ): Observable<AdminAgentEvalRunDto> {
    return this.http.post<AdminAgentEvalRunDto>(
      `/api/admin/ai/agents/${encodeURIComponent(agentKey)}/versions/${encodeURIComponent(versionId)}/evaluate`,
      { targetLanguage, threshold: threshold ?? null },
    );
  }

  publishVersion(agentKey: string, versionId: string): Observable<AdminAgentVersionDto> {
    return this.http.post<AdminAgentVersionDto>(
      `/api/admin/ai/agents/${encodeURIComponent(agentKey)}/versions/${encodeURIComponent(versionId)}/publish`,
      {},
    );
  }

  rollbackAgent(
    agentKey: string,
    targetVersionId: string | null = null,
  ): Observable<AdminAgentVersionDto> {
    return this.http.post<AdminAgentVersionDto>(
      `/api/admin/ai/agents/${encodeURIComponent(agentKey)}/rollback`,
      { targetVersionId },
    );
  }

  runPlayground(request: PlaygroundRunRequest): Observable<PlaygroundRunResultDto> {
    return this.http.post<PlaygroundRunResultDto>('/api/admin/ai/playground/run', request);
  }

  getUsageSummary(
    period: '7d' | '30d' | '90d' = '30d',
    agentKey = 'all',
    targetLanguage = 'all',
  ): Observable<AdminAiUsageSummaryDto> {
    let params = new HttpParams().set('period', period);
    if (agentKey && agentKey !== 'all') params = params.set('agentKey', agentKey);
    if (targetLanguage && targetLanguage !== 'all')
      params = params.set('targetLanguage', targetLanguage);
    return this.http.get<AdminAiUsageSummaryDto>('/api/admin/ai/usage/summary', { params });
  }

  queryLogs(query: {
    period?: string;
    agentKey?: string;
    targetLanguage?: string;
    status?: string;
    traceId?: string;
    page?: number;
    pageSize?: number;
  }): Observable<AdminAiExecutionLogsPageDto> {
    let params = new HttpParams();
    if (query.period) params = params.set('period', query.period);
    if (query.agentKey && query.agentKey !== 'all') params = params.set('agentKey', query.agentKey);
    if (query.targetLanguage && query.targetLanguage !== 'all')
      params = params.set('targetLanguage', query.targetLanguage);
    if (query.status && query.status !== 'all') params = params.set('status', query.status);
    if (query.traceId) params = params.set('traceId', query.traceId);
    params = params.set('page', String(query.page ?? 1));
    params = params.set('pageSize', String(query.pageSize ?? 20));
    return this.http.get<AdminAiExecutionLogsPageDto>('/api/admin/ai/logs', { params });
  }

  querySafetyReports(query: {
    status?: string;
    agentKey?: string;
    page?: number;
    pageSize?: number;
  }): Observable<AdminAiSafetyReportsPageDto> {
    let params = new HttpParams();
    if (query.status && query.status !== 'all') params = params.set('status', query.status);
    if (query.agentKey && query.agentKey !== 'all') params = params.set('agentKey', query.agentKey);
    params = params.set('page', String(query.page ?? 1));
    params = params.set('pageSize', String(query.pageSize ?? 20));
    return this.http.get<AdminAiSafetyReportsPageDto>('/api/admin/ai/reports', { params });
  }

  updateSafetyReportStatus(
    reportId: string,
    status: string,
    resolutionNote: string | null,
  ): Observable<AdminAiSafetyReportDto> {
    return this.http.patch<AdminAiSafetyReportDto>(
      `/api/admin/ai/reports/${encodeURIComponent(reportId)}`,
      { status, resolutionNote },
    );
  }
}
