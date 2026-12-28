import { ApplicationRef, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { BehaviorSubject, of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { AdminAiApiService, type AdminAgentVersionDto } from './admin-ai-api.service';
import { AgentEditor } from './agent-editor';
import { AdminAiSelection } from './admin-ai-selection';

const version = (agentKey: string) =>
  ({
    agentKey,
    id: agentKey + '-v2',
    isActive: true,
    status: 'Draft',
    promptVersion: 'two',
    model: 'local',
    provider: 'OpenAiCompatible',
    temperature: 0.1,
    maxOutputTokens: 512,
    schemaVersion: '2',
    timeoutSeconds: 61,
    enabledToolsJson: '["test"]',
    inputPricePer1kTokensUsd: 1.1,
    outputPricePer1kTokensUsd: 2.2,
    systemPromptTemplate: 'old',
  }) as AdminAgentVersionDto;

function setup() {
  const params = new BehaviorSubject(convertToParamMap({ tab: 'knowledge' }));
  const pending = new Subject<AdminAgentVersionDto>();
  const api = {
    listAgents: vi.fn(() => of([{ agentKey: 'a' }, { agentKey: 'b' }])),
    getAgentDetail: vi.fn((agentKey: string) =>
      of({
        agentKey,
        versions: [version(agentKey)],
        minTemperature: 0,
        maxTemperature: 1,
        minOutputTokens: 1,
        maxOutputTokens: 4096,
      }),
    ),
    updateDraftVersion: vi.fn(() => pending),
    evaluateVersion: vi.fn(() => of({ passed: true, passRate: 1, totalCases: 2, passedCases: 2 })),
    publishVersion: vi.fn(() => throwError(() => new Error('blocked'))),
    rollbackAgent: vi.fn(() => of(version('a'))),
  };
  const navigate = vi.fn();
  TestBed.configureTestingModule({
    providers: [
      AdminAiSelection,
      AgentEditor,
      { provide: Router, useValue: { navigate } },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { queryParamMap: params.value }, queryParamMap: params },
      },
      { provide: AdminAiApiService, useValue: api },
      { provide: LanguageRegistryStore, useValue: { languageSelection: () => signal('de') } },
    ],
  });
  const editor = TestBed.inject(AgentEditor);
  const open = async (tab: string, agent = 'a') => {
    params.next(convertToParamMap({ tab, agent }));
    TestBed.tick();
    await TestBed.inject(ApplicationRef).whenStable();
    TestBed.tick();
  };
  return { editor, open, api, navigate, pending };
}

it('loads only the active panel, reuses the agent detail and preserves a draft across tabs', async () => {
  const { editor, api, open, navigate } = setup();
  await open('knowledge');
  await open('translations');
  expect(api.listAgents).not.toHaveBeenCalled();
  expect(navigate).toHaveBeenCalledWith(['/admin/settings'], {
    queryParams: { tab: 'integrations' },
    replaceUrl: true,
  });
  await open('logs');
  expect(api.getAgentDetail).not.toHaveBeenCalled();
  await open('agents');
  await open('playground');
  expect(api.getAgentDetail).toHaveBeenCalledOnce();
  editor.draft()!.draftTemplate.set('Unsaved');
  await open('reports');
  await open('playground');
  expect(editor.draft()?.draftTemplate()).toBe('Unsaved');
  editor.selection.open('logs', 'b');
  expect(navigate).toHaveBeenCalledWith(
    [],
    expect.objectContaining({ queryParams: { tab: 'logs', agent: 'b' } }),
  );
});

it('uses the selected version configuration and ignores a late response for another agent', async () => {
  const { editor, api, open, pending } = setup();
  await open('playground');
  const request = editor.saveDraftVersion();
  expect(api.updateDraftVersion).toHaveBeenCalledWith(
    'a',
    'a-v2',
    expect.objectContaining({
      model: 'local',
      provider: 'OpenAiCompatible',
      schemaVersion: '2',
      timeoutSeconds: 61,
      enabledToolsJson: '["test"]',
      inputPricePer1kTokensUsd: 1.1,
      outputPricePer1kTokensUsd: 2.2,
    }),
  );
  await open('playground', 'b');
  editor.draft()!.draftTemplate.set('B');
  pending.next(version('a'));
  await request;
  expect(editor.draft()!.draftTemplate()).toBe('B');
  expect(editor.draft()!.editingDraftId()).toBe('b-v2');
  expect(editor.feedbackMessage()).toBeNull();
});

it('evaluates a specific version, keeps it after rejected publication and passes the exact rollback id', async () => {
  const { editor, api, open } = setup();
  await open('agents');
  await editor.runGoldenEval(version('a'));
  expect(api.evaluateVersion).toHaveBeenCalledWith('a', 'a-v2', 'de');
  await editor.publishVersion(version('a'));
  expect(editor.feedbackTone()).toBe('error');
  expect(editor.draft()?.editingDraftId()).toBe('a-v2');
  await editor.rollbackAgent('a', 'a-v1');
  expect(api.rollbackAgent).toHaveBeenCalledWith('a', 'a-v1');
});

it('allows selecting a catalog model or custom model ID and saving draft version', async () => {
  const { editor, api, open } = setup();
  const createVersion = vi.fn(() => of({ ...version('a'), id: 'a-v3', version: 3, model: 'qwen2.5:14b' }));
  (api as Record<string, unknown>)['createVersion'] = createVersion;
  (api as Record<string, unknown>)['getRuntimeConfig'] = vi.fn(() =>
    of({
      activeProvider: 'Ollama',
      defaultModel: 'langlab-chat',
      region: 'local',
      enforceEuResidency: true,
      allowRequestModelOverride: true,
      isLocalInference: true,
      timeoutSeconds: 180,
      defaultMonthlySpendCapUsd: 25,
      embeddingProvider: 'None',
      embeddingModel: '',
      providers: [
        {
          name: 'Ollama',
          isActive: true,
          isConfigured: true,
          isLocal: true,
          defaultModel: 'langlab-chat',
          region: 'local',
          endpointConfigured: true,
          reachable: true,
        },
        {
          name: 'OpenAI',
          isActive: false,
          isConfigured: true,
          isLocal: false,
          defaultModel: 'gpt-4.1-mini',
          region: null,
          endpointConfigured: true,
          reachable: null,
        },
      ],
      models: [
        {
          provider: 'Ollama',
          model: 'langlab-chat',
          label: 'LangLab Chat',
          inputPricePer1kTokensUsd: 0,
          outputPricePer1kTokensUsd: 0,
          isInstalledLocally: true,
          isConfiguredDefault: true,
          isRecommended: true,
        },
        {
          provider: 'OpenAI',
          model: 'gpt-4.1-mini',
          label: 'GPT-4.1 mini',
          inputPricePer1kTokensUsd: 0.0004,
          outputPricePer1kTokensUsd: 0.0016,
          isInstalledLocally: false,
          isConfiguredDefault: true,
          isRecommended: true,
        },
      ],
    }),
  );

  await open('playground');
  editor.onProviderChange('OpenAI');
  expect(editor.draft()!.draftProvider()).toBe('OpenAI');
  expect(editor.draft()!.draftModel()).toBe('gpt-4.1-mini');
  expect(editor.draft()!.draftInputPrice()).toBe('0.0004');

  editor.onModelChange('__custom__');
  editor.draft()!.customModel.set('qwen2.5:14b');
  editor.draft()!.editingDraftId.set(null);
  expect(editor.effectiveDraftModel()).toBe('qwen2.5:14b');

  await editor.saveDraftVersion();
  expect(createVersion).toHaveBeenCalledWith(
    'a',
    expect.objectContaining({
      provider: 'OpenAI',
      model: 'qwen2.5:14b',
      inputPricePer1kTokensUsd: 0.0004,
      outputPricePer1kTokensUsd: 0.0016,
    }),
  );
});

it('filters models strictly by selected provider, excludes embeddings, and never leaks other provider models', async () => {
  const { editor, api, open } = setup();
  (api as Record<string, unknown>)['getRuntimeConfig'] = vi.fn(() =>
    of({
      activeProvider: 'Ollama',
      defaultModel: 'qwen2.5:3b',
      region: 'local',
      enforceEuResidency: true,
      allowRequestModelOverride: true,
      isLocalInference: true,
      timeoutSeconds: 180,
      defaultMonthlySpendCapUsd: 25,
      embeddingProvider: 'Ollama',
      embeddingModel: 'nomic-embed-text',
      providers: [
        {
          name: 'Ollama',
          isActive: true,
          isConfigured: true,
          isLocal: true,
          defaultModel: 'qwen2.5:3b',
          region: 'local',
          endpointConfigured: true,
          reachable: true,
          canManageModels: true,
          managementMode: 'ollama_pull',
        },
        {
          name: 'AzureAI',
          isActive: false,
          isConfigured: false,
          isLocal: false,
          defaultModel: '',
          region: 'swedencentral',
          endpointConfigured: false,
          reachable: null,
          canManageModels: false,
          managementMode: 'azure_deployment',
        },
        {
          name: 'OpenAI',
          isActive: false,
          isConfigured: false,
          isLocal: false,
          defaultModel: '',
          region: null,
          endpointConfigured: false,
          reachable: null,
          canManageModels: false,
          managementMode: null,
        },
      ],
      models: [
        {
          provider: 'Ollama',
          model: 'qwen2.5:3b',
          label: 'qwen2.5:3b',
          inputPricePer1kTokensUsd: 0,
          outputPricePer1kTokensUsd: 0,
          isInstalledLocally: true,
          isConfiguredDefault: true,
          isRecommended: false,
          sizeLabel: '1.8 GB',
          details: '3.1B',
          canActivate: false,
          canDelete: false,
          modelKind: 'chat',
          isConfiguredEmbedding: false,
        },
        {
          provider: 'Ollama',
          model: 'gemma4:e4b',
          label: 'gemma4:e4b',
          inputPricePer1kTokensUsd: 0,
          outputPricePer1kTokensUsd: 0,
          isInstalledLocally: true,
          isConfiguredDefault: false,
          isRecommended: false,
          sizeLabel: '6.1 GB',
          details: '7.5B',
          canActivate: true,
          canDelete: true,
          modelKind: 'chat',
          isConfiguredEmbedding: false,
        },
        {
          provider: 'Ollama',
          model: 'nomic-embed-text:latest',
          label: 'nomic-embed-text:latest',
          inputPricePer1kTokensUsd: 0,
          outputPricePer1kTokensUsd: 0,
          isInstalledLocally: true,
          isConfiguredDefault: false,
          isRecommended: false,
          sizeLabel: '262 MB',
          details: '137M',
          canActivate: false,
          canDelete: false,
          modelKind: 'embedding',
          isConfiguredEmbedding: true,
        },
      ],
    }),
  );

  await open('playground');

  // Switch to Ollama: should see ONLY Ollama chat models (no embedding) + custom option
  editor.onProviderChange('Ollama');
  expect(editor.draft()!.draftModel()).toBe('qwen2.5:3b');
  const ollamaOptions = editor.modelSelectOptions().map((o) => o.value);
  expect(ollamaOptions).toContain('qwen2.5:3b');
  expect(ollamaOptions).toContain('gemma4:e4b');
  expect(ollamaOptions).not.toContain('nomic-embed-text:latest');

  // Switch to OpenAI (0 live models, 0 saved versions): must NOT leak Ollama models!
  editor.onProviderChange('OpenAI');
  expect(editor.draft()!.draftModel()).toBe('__custom__');
  expect(editor.draft()!.customModel()).toBe('');
  const openAiOptions = editor.modelSelectOptions().map((o) => o.value);
  expect(openAiOptions).not.toContain('qwen2.5:3b');
  expect(openAiOptions).not.toContain('gemma4:e4b');
  expect(openAiOptions).toEqual(['__custom__']);

  // Switch back to Ollama: automatically restores Ollama default chat model
  editor.onProviderChange('Ollama');
  expect(editor.draft()!.draftModel()).toBe('qwen2.5:3b');
});
