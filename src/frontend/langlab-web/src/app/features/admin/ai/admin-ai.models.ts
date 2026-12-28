import type { NumberBounds } from '../../../shared/ui/input/number-input';

export interface AdminAiAgentSummaryDto {
  readonly agentKey: string;
  readonly isEnabled: boolean;
  readonly activeVersionId: string | null;
  readonly activeVersion: number;
  readonly provider: string;
  readonly model: string;
  readonly promptVersion: string;
  readonly schemaVersion: string;
  readonly temperature: number;
  readonly maxOutputTokens: number;
  readonly timeoutSeconds: number;
  readonly status: string;
  readonly evalStatus: 'NotRun' | 'Passed' | 'Failed' | string;
  readonly evalPassRate: number | null;
  readonly publishedAtUtc: string | null;
  readonly totalVersions: number;
  readonly hasRollbackTarget: boolean;
  readonly latestDraftVersionId: string | null;
}

export interface AdminAgentVersionDto {
  readonly id: string;
  readonly agentKey: string;
  readonly version: number;
  readonly provider: string;
  readonly model: string;
  readonly promptVersion: string;
  readonly schemaVersion: string;
  readonly systemPromptTemplate: string;
  readonly enabledToolsJson: string;
  readonly languageOverridesJson: string;
  readonly temperature: number;
  readonly maxOutputTokens: number;
  readonly timeoutSeconds: number;
  readonly inputPricePer1kTokensUsd: number;
  readonly outputPricePer1kTokensUsd: number;
  readonly isActive: boolean;
  readonly isEnabled: boolean;
  readonly status: 'Draft' | 'Published' | 'Archived' | string;
  readonly notes: string | null;
  readonly publishedAtUtc: string | null;
  readonly publishedBy: string | null;
  readonly evalStatus: 'NotRun' | 'Passed' | 'Failed' | string;
  readonly evalPassRate: number | null;
  readonly evalPassedAtUtc: string | null;
  readonly evalSummaryJson: string | null;
  readonly createdAtUtc: string;
}

export interface AdminAgentEvalCaseDto {
  readonly caseId: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly inputPreview: string;
  readonly passed: boolean;
  readonly failureReason: string | null;
}

export interface AdminAgentEvalRunDto {
  readonly id: string;
  readonly agentVersionId: string;
  readonly agentKey: string;
  readonly targetLanguage: string;
  readonly totalCases: number;
  readonly passedCases: number;
  readonly passRate: number;
  readonly threshold: number;
  readonly passed: boolean;
  readonly cases: readonly AdminAgentEvalCaseDto[];
  readonly executedBy: string | null;
  readonly executedAtUtc: string;
}

export const AI_PROVIDER_NAMES = {
  ollama: 'Ollama',
  azureAi: 'AzureAI',
  openAi: 'OpenAI',
} as const;

export const AI_MANAGEMENT_MODES = {
  ollamaPull: 'ollama_pull',
  azureDeployment: 'azure_deployment',
} as const;

export const AI_MODEL_KINDS = {
  chat: 'chat',
  embedding: 'embedding',
} as const;

export const AZURE_DEPLOYMENT_SKUS = [
  'GlobalStandard',
  'DataZoneStandard',
  'Standard',
  'ProvisionedManaged',
] as const;

export const AZURE_DEPLOYMENT_LIMITS = {
  minCapacity: 1,
  maxCapacity: 10000,
  defaultCapacity: 10,
  defaultSku: AZURE_DEPLOYMENT_SKUS[0],
} as const;

export interface AdminAiProviderStatusDto {
  readonly name: string;
  readonly isActive: boolean;
  readonly isConfigured: boolean;
  readonly isLocal: boolean;
  readonly defaultModel: string;
  readonly region: string | null;
  readonly endpointConfigured: boolean;
  readonly reachable: boolean | null;
  readonly canManageModels: boolean;
  readonly managementMode: string | null;
}

export interface AdminAiModelOptionDto {
  readonly provider: string;
  readonly model: string;
  readonly label: string;
  readonly inputPricePer1kTokensUsd: number;
  readonly outputPricePer1kTokensUsd: number;
  readonly isInstalledLocally: boolean;
  readonly isConfiguredDefault: boolean;
  readonly isRecommended: boolean;
  readonly sizeLabel: string | null;
  readonly details: string | null;
  readonly canActivate: boolean;
  readonly canDelete: boolean;
  readonly modelKind: 'chat' | 'embedding' | string;
  readonly isConfiguredEmbedding: boolean;
}

export interface PullOllamaModelRequest {
  readonly model: string;
  readonly setAsDefault: boolean;
}

export interface CreateAzureDeploymentRequest {
  readonly deploymentName: string;
  readonly modelName: string;
  readonly modelVersion: string | null;
  readonly skuName: string;
  readonly skuCapacity: number;
  readonly setAsDefault: boolean;
}

export interface SetDefaultAiModelRequest {
  readonly provider: string;
  readonly model: string;
}

export interface AdminAiModelActionResultDto {
  readonly provider: string;
  readonly model: string;
  readonly activated: boolean;
  readonly status: string;
  readonly message: string;
}

export interface AdminAiRuntimeDto {
  readonly activeProvider: string;
  readonly defaultModel: string;
  readonly region: string;
  readonly enforceEuResidency: boolean;
  readonly allowRequestModelOverride: boolean;
  readonly isLocalInference: boolean;
  readonly timeoutSeconds: number;
  readonly defaultMonthlySpendCapUsd: number;
  readonly embeddingProvider: string;
  readonly embeddingModel: string;
  readonly providers: readonly AdminAiProviderStatusDto[];
  readonly models: readonly AdminAiModelOptionDto[];
}

export interface AdminAgentDetailDto {
  readonly effectiveProvider: string;
  readonly effectiveModel: string;
  readonly minTemperature: number;
  readonly maxTemperature: number;
  readonly defaultTemperature: number;
  readonly minOutputTokens: number;
  readonly maxOutputTokens: number;
  readonly defaultOutputTokens: number;
  readonly agentKey: string;
  readonly isEnabled: boolean;
  readonly versions: readonly AdminAgentVersionDto[];
  readonly recentEvalRuns: readonly AdminAgentEvalRunDto[];
}

export interface CreateAgentVersionRequest {
  readonly provider: string;
  readonly model: string;
  readonly promptVersion: string;
  readonly schemaVersion: string;
  readonly systemPromptTemplate: string;
  readonly enabledToolsJson: string;
  readonly languageOverridesJson: string;
  readonly temperature: number;
  readonly maxOutputTokens: number;
  readonly timeoutSeconds: number;
  readonly inputPricePer1kTokensUsd: number;
  readonly outputPricePer1kTokensUsd: number;
  readonly notes: string | null;
}

export interface PlaygroundRunRequest {
  readonly agentKey: string;
  readonly versionId: string | null;
  readonly systemPromptTemplate: string | null;
  readonly languageOverridesJson: string | null;
  readonly model: string | null;
  readonly provider?: string | null;
  readonly temperature: number | null;
  readonly maxOutputTokens: number | null;
  readonly targetLanguage: string;
  readonly targetVariant: string | null;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly sampleInput: string;
}

export interface PlaygroundRunResultDto {
  readonly agentKey: string;
  readonly model: string;
  readonly provider: string;
  readonly languageOverrideKey: string;
  readonly renderedSystemPrompt: string;
  readonly rawOutput: string;
  readonly inputTokens: number;
  readonly outputTokens: number;
  readonly costUsd: number;
  readonly costEur: number;
  readonly durationMs: number;
  readonly inputModerationAllowed: boolean;
  readonly outputModerationAllowed: boolean;
  readonly promptInjectionDetected: boolean;
  readonly moderationMessage: string | null;
  readonly traceId: string;
}

export interface AdminAiBreakdownItemDto {
  readonly key: string;
  readonly requests: number;
  readonly errors: number;
  readonly inputTokens: number;
  readonly outputTokens: number;
  readonly costUsd: number;
  readonly costEur: number;
  readonly avgDurationMs: number;
}

export interface AdminAiDailyUsageDto {
  readonly date: string;
  readonly requests: number;
  readonly errors: number;
  readonly tokens: number;
  readonly costUsd: number;
  readonly costEur: number;
}

export interface AdminAiUsageSummaryDto {
  readonly period: string;
  readonly agentKey: string | null;
  readonly targetLanguage: string | null;
  readonly totalRequests: number;
  readonly succeededRequests: number;
  readonly errorRequests: number;
  readonly errorRatePercent: number;
  readonly totalInputTokens: number;
  readonly totalOutputTokens: number;
  readonly totalCostUsd: number;
  readonly totalCostEur: number;
  readonly avgDurationMs: number;
  readonly p95DurationMs: number;
  readonly byAgent: readonly AdminAiBreakdownItemDto[];
  readonly byLanguage: readonly AdminAiBreakdownItemDto[];
  readonly byModel: readonly AdminAiBreakdownItemDto[];
  readonly dailySeries: readonly AdminAiDailyUsageDto[];
}

export interface AdminAiExecutionLogDto {
  readonly id: string;
  readonly anonymizedUserHash: string;
  readonly agentKey: string;
  readonly provider: string;
  readonly model: string;
  readonly promptVersion: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly inputTokens: number;
  readonly outputTokens: number;
  readonly costUsd: number;
  readonly costEur: number;
  readonly durationMs: number;
  readonly status: string;
  readonly errorCode: string | null;
  readonly traceId: string;
  readonly createdAtUtc: string;
}

export interface AdminAiExecutionLogsPageDto {
  readonly items: readonly AdminAiExecutionLogDto[];
  readonly totalCount: number;
  readonly page: number;
  readonly pageSize: number;
}

export interface AdminAiSafetyReportDto {
  readonly id: string;
  readonly anonymizedUserHash: string;
  readonly agentKey: string;
  readonly traceId: string;
  readonly reason: string;
  readonly snippet: string | null;
  readonly status: 'Open' | 'Reviewed' | 'Resolved' | 'Dismissed' | string;
  readonly resolutionNote: string | null;
  readonly reviewedBy: string | null;
  readonly reviewedAtUtc: string | null;
  readonly createdAtUtc: string;
}

export interface AdminAiSafetyReportsPageDto {
  readonly items: readonly AdminAiSafetyReportDto[];
  readonly totalCount: number;
  readonly page: number;
  readonly pageSize: number;
}

export const providerNumberFields = [
  'priority',
  'timeoutSeconds',
  'retryCount',
  'requestsPerMinute',
  'monthlyCharacterLimit',
  'circuitFailures',
  'circuitSeconds',
  'pricePerMillion',
] as const;
export type ProviderNumberField = (typeof providerNumberFields)[number];

export interface TranslationRules extends Record<ProviderNumberField, NumberBounds> {
  readonly contentTypes: readonly string[];
  readonly accessTypes: readonly string[];
  readonly sortOptions: readonly string[];
  readonly managedProvider: string;
  readonly regionPattern: string;
  readonly languagePattern: string;
  readonly languageCodeMaxLength: number;
  readonly languagesMaxLength: number;
  readonly textMaxLength: number;
  readonly translationMaxLength: number;
  readonly pageSize: number;
}

export interface TranslationSettings {
  name: string;
  enabled: boolean;
  priority: number;
  timeoutSeconds: number;
  retryCount: number;
  requestsPerMinute: number;
  monthlyCharacterLimit: number;
  allowFallback: boolean;
  endpoint: string;
  circuitFailures: number;
  circuitSeconds: number;
  pricePerMillion: number;
  region: string;
  languages: string;
  policyRevision?: string;
  updatedAtUtc?: string | null;
}

export interface TranslationRouteCandidate {
  readonly provider: string;
  readonly priority: number;
  readonly enabled: boolean;
  readonly ready: boolean;
  readonly circuitOpen: boolean;
  readonly eligible: boolean;
  readonly reason: string;
}

export interface TranslationRoutePreview {
  readonly operation: string;
  readonly sourceLanguage: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly selectedPrimary: string | null;
  readonly candidates: readonly TranslationRouteCandidate[];
}

export interface TranslationPolicyRevision {
  readonly revision: string;
  readonly actor: string;
  readonly at: string;
  readonly settings: Partial<TranslationSettings>;
}

export interface StoredTranslation {
  id: string;
  revision: string;
  sourceLanguage: string;
  targetLanguage: string;
  sourceText: string;
  translatedText: string;
  context: string;
  provider: string;
  model: string;
  isManual: boolean;
  standard: boolean;
  updatedAtUtc: string;
}

export interface TranslationUsage {
  provider: string;
  status: string;
  requests: number;
  characters: number;
  costUsd: number;
}
