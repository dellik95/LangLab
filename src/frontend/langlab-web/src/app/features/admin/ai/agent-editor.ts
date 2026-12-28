import { I18nStore } from '../../../core/i18n/i18n.store';
import { parseNumberInput } from '../../../shared/ui/input/number-input';
import {
  computed,
  effect,
  inject,
  linkedSignal,
  signal,
  DestroyRef,
  Injectable,
} from '@angular/core';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom, type Observable } from 'rxjs';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import type { UiSelectOption } from '../../../shared/ui';
import {
  AI_MODEL_KINDS,
  AdminAgentEvalRunDto,
  AdminAgentVersionDto,
  AdminAiApiService,
  AdminAiModelOptionDto,
} from './admin-ai-api.service';
import { AdminAiSelection } from './admin-ai-selection';

export const CUSTOM_MODEL_VALUE = '__custom__';

function normalizeProvider(name: string): string {
  const value = name.trim().toLowerCase();
  if (value === 'azureopenai' || value === 'azureai' || value === 'azure') return 'azureai';
  return value;
}

function canonicalProviderName(name: string): string {
  const trimmed = name.trim();
  const normalized = normalizeProvider(trimmed);
  if (normalized === 'azureai') return 'AzureAI';
  if (normalized === 'ollama') return 'Ollama';
  if (normalized === 'openai') return 'OpenAI';
  return trimmed;
}

function isValidJsonKind(raw: string, kind: 'object' | 'array'): boolean {
  const trimmed = raw.trim();
  if (!trimmed) return true;
  try {
    const parsed = JSON.parse(trimmed);
    if (parsed === null || typeof parsed !== 'object') return false;
    return kind === 'array' ? Array.isArray(parsed) : !Array.isArray(parsed);
  } catch {
    return false;
  }
}

class AgentDraft {
  readonly editingDraftId = signal<string | null>(null);
  readonly draftProvider = signal('');
  readonly draftModel = signal('');
  readonly customModel = signal('');
  readonly draftPromptVersion = signal('');
  readonly draftTemperature = signal('');
  readonly draftMaxTokens = signal('');
  readonly draftTimeoutSeconds = signal('');
  readonly draftInputPrice = signal('');
  readonly draftOutputPrice = signal('');
  readonly draftEnabledTools = signal('[]');
  readonly draftNotes = signal('');
  readonly draftTemplate = signal('');
  readonly draftLanguageOverrides = signal('{}');

  constructor(
    readonly base: AdminAgentVersionDto,
    copy = false,
  ) {
    this.editingDraftId.set(!copy && base.status === 'Draft' ? base.id : null);
    this.draftProvider.set(canonicalProviderName(base.provider));
    this.draftModel.set(base.model);
    this.customModel.set('');
    this.draftPromptVersion.set(
      copy ? `${base.agentKey}-v${base.version + 1}` : base.promptVersion,
    );
    this.draftTemperature.set(String(base.temperature));
    this.draftMaxTokens.set(String(base.maxOutputTokens));
    this.draftTimeoutSeconds.set(String(base.timeoutSeconds));
    this.draftInputPrice.set(String(base.inputPricePer1kTokensUsd));
    this.draftOutputPrice.set(String(base.outputPricePer1kTokensUsd));
    this.draftEnabledTools.set(base.enabledToolsJson || '[]');
    this.draftNotes.set(copy ? '' : (base.notes ?? ''));
    this.draftTemplate.set(base.systemPromptTemplate);
    this.draftLanguageOverrides.set(base.languageOverridesJson || '{}');
  }
}

@Injectable()
export class AgentEditor {
  private readonly api = inject(AdminAiApiService);
  private readonly languages = inject(LanguageRegistryStore);
  private readonly i18n = inject(I18nStore);
  readonly selection = inject(AdminAiSelection);
  private readonly destroy = inject(DestroyRef);
  readonly agentDetail = this.selection.agentDetail;
  readonly runtime = this.selection.runtime;
  readonly selectedAgentKey = this.selection.selectedAgentKey;
  private readonly drafts = signal(new Map<string, AgentDraft>());
  readonly draft = computed(() => this.drafts().get(this.selectedAgentKey()));

  readonly providerSelectOptions = computed<readonly UiSelectOption[]>(() => {
    const map = new Map<string, UiSelectOption>();
    const runtime = this.runtime();
    for (const p of runtime?.providers ?? []) {
      const badge = p.isActive
        ? this.i18n.translate('admin.aiProviderActiveBadge')
        : p.isConfigured
          ? this.i18n.translate('admin.aiProviderConfiguredBadge')
          : undefined;
      map.set(p.name, { value: p.name, label: p.name, badge });
    }
    for (const v of this.agentDetail()?.versions ?? []) {
      const canonical = canonicalProviderName(v.provider);
      if (canonical && !map.has(canonical)) {
        map.set(canonical, { value: canonical, label: canonical });
      }
    }
    const current = canonicalProviderName(this.draft()?.draftProvider() ?? '');
    if (current && !map.has(current)) {
      map.set(current, { value: current, label: current });
    }
    return [...map.values()];
  });

  readonly isDraftMatchingActiveRuntime = computed(() => {
    const rt = this.runtime();
    const draft = this.draft();
    if (!rt || !draft) return true;
    return (
      normalizeProvider(draft.draftProvider()) === normalizeProvider(rt.activeProvider) &&
      this.effectiveDraftModel().toLowerCase() === rt.defaultModel.trim().toLowerCase()
    );
  });

  syncDraftWithActiveRuntime(): void {
    const rt = this.runtime();
    const draft = this.draft();
    if (!rt || !draft) return;
    draft.draftProvider.set(canonicalProviderName(rt.activeProvider));
    draft.draftModel.set(rt.defaultModel);
    draft.customModel.set('');
  }

  readonly selectedProviderStatus = computed(() => {
    const selectedProvider = normalizeProvider(this.draft()?.draftProvider() ?? '');
    if (!selectedProvider) return null;
    return (
      this.runtime()?.providers.find((p) => normalizeProvider(p.name) === selectedProvider) ?? null
    );
  });

  readonly selectedProviderModels = computed(() => {
    const selectedProvider = normalizeProvider(this.draft()?.draftProvider() ?? '');
    const chatModels = (this.runtime()?.models ?? []).filter(
      (m) => m.modelKind !== AI_MODEL_KINDS.embedding,
    );
    if (!selectedProvider) return chatModels;
    return chatModels.filter((m) => normalizeProvider(m.provider) === selectedProvider);
  });

  readonly modelSelectOptions = computed<readonly UiSelectOption[]>(() => {
    const selectedProvider = normalizeProvider(this.draft()?.draftProvider() ?? '');
    const seen = new Map<string, UiSelectOption>();

    const addOption = (value: string, label: string, badge?: string) => {
      const trimmed = value.trim();
      if (!trimmed || trimmed === CUSTOM_MODEL_VALUE || seen.has(trimmed)) return;
      seen.set(trimmed, { value: trimmed, label, badge });
    };

    for (const m of this.selectedProviderModels()) {
      const badge = m.isConfiguredDefault
        ? this.i18n.translate('admin.aiModelDefaultBadge')
        : m.isInstalledLocally
          ? this.i18n.translate('admin.aiModelLocalBadge')
          : m.isRecommended
            ? this.i18n.translate('admin.aiModelRecommendedBadge')
            : undefined;
      addOption(m.model, m.label || m.model, badge);
    }

    for (const v of this.agentDetail()?.versions ?? []) {
      if (!selectedProvider || normalizeProvider(v.provider) === selectedProvider) {
        addOption(v.model, v.model);
      }
    }

    const current = this.draft()?.draftModel().trim();
    const belongsToOtherProvider =
      !!selectedProvider &&
      !!current &&
      (this.runtime()?.models ?? []).some(
        (m) =>
          m.model.toLowerCase() === current.toLowerCase() &&
          normalizeProvider(m.provider) !== selectedProvider,
      );
    if (current && current !== CUSTOM_MODEL_VALUE && !belongsToOtherProvider && !seen.has(current)) {
      addOption(current, current);
    }

    const options = [...seen.values()];
    options.push({
      value: CUSTOM_MODEL_VALUE,
      label: this.i18n.translate('admin.aiCustomModelOption'),
    });
    return options;
  });

  readonly isCustomModel = computed(() => this.draft()?.draftModel() === CUSTOM_MODEL_VALUE);

  readonly effectiveDraftModel = computed(() => {
    const draft = this.draft();
    if (!draft) return '';
    return draft.draftModel() === CUSTOM_MODEL_VALUE
      ? draft.customModel().trim()
      : draft.draftModel().trim();
  });

  readonly busy = signal(false);
  readonly evaluatingVersionId = signal<string | null>(null);
  readonly feedbackMessage = linkedSignal({
    source: this.draft,
    computation: (): string | null => null,
  });
  readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  readonly latestEvalRun = linkedSignal({
    source: this.draft,
    computation: (): AdminAgentEvalRunDto | null => null,
  });
  readonly pgTargetLanguage = this.languages.languageSelection();
  readonly editingDraftVersion = computed(() => {
    const id = this.draft()?.editingDraftId();
    return this.agentDetail()?.versions.find((v) => v.id === id && v.status === 'Draft') ?? null;
  });

  readonly temperature = computed(() => {
    const limits = this.agentDetail();
    return (
      limits &&
      parseNumberInput(this.draft()?.draftTemperature() ?? '', {
        min: limits.minTemperature,
        max: limits.maxTemperature,
      })
    );
  });
  readonly outputTokens = computed(() => {
    const limits = this.agentDetail();
    return (
      limits &&
      parseNumberInput(this.draft()?.draftMaxTokens() ?? '', {
        min: limits.minOutputTokens,
        max: limits.maxOutputTokens,
        integer: true,
      })
    );
  });
  readonly timeoutSeconds = computed(() =>
    parseNumberInput(this.draft()?.draftTimeoutSeconds() ?? '', {
      min: 5,
      max: 120,
      integer: true,
    }),
  );
  readonly inputPrice = computed(() =>
    parseNumberInput(this.draft()?.draftInputPrice() ?? '', { min: 0, max: 100 }),
  );
  readonly outputPrice = computed(() =>
    parseNumberInput(this.draft()?.draftOutputPrice() ?? '', { min: 0, max: 100 }),
  );
  readonly enabledToolsValid = computed(() =>
    isValidJsonKind(this.draft()?.draftEnabledTools() ?? '[]', 'array'),
  );
  readonly languageOverridesValid = computed(() =>
    isValidJsonKind(this.draft()?.draftLanguageOverrides() ?? '{}', 'object'),
  );
  readonly generationSettings = computed(() => {
    const temperature = this.temperature();
    const maxOutputTokens = this.outputTokens();
    return temperature === null || maxOutputTokens === null
      ? null
      : { temperature, maxOutputTokens };
  });
  readonly canSaveDraft = computed(
    () =>
      this.generationSettings() !== null &&
      this.effectiveDraftModel().length > 0 &&
      (this.draft()?.draftProvider().trim().length ?? 0) > 0 &&
      this.timeoutSeconds() !== null &&
      this.inputPrice() !== null &&
      this.outputPrice() !== null &&
      this.enabledToolsValid() &&
      this.languageOverridesValid(),
  );

  constructor() {
    effect(() => {
      const row = this.agentDetail();
      const base = row?.versions.find((v) => v.isActive) ?? row?.versions[0];
      if (base && !this.draft()) this.choose(base);
    });
  }

  private choose(version: AdminAgentVersionDto, copy = false) {
    this.drafts.update((rows) =>
      new Map(rows).set(version.agentKey, new AgentDraft(version, copy)),
    );
  }

  openDraftEditorFromLatest() {
    const versions = this.agentDetail()?.versions;
    const base = versions?.find((v) => v.isActive) ?? versions?.[0];
    if (base) this.loadVersionInPlayground(base, true);
  }

  loadVersionInPlayground(v: AdminAgentVersionDto, copy = false) {
    if (this.busy()) return;
    this.choose(v, copy);
    this.selection.open('playground', v.agentKey);
  }

  resetDraft(): void {
    const current = this.draft();
    if (!current || this.busy()) return;
    this.choose(current.base, current.editingDraftId() === null);
  }

  onProviderChange(provider: string): void {
    const draft = this.draft();
    if (!draft) return;
    const previousProvider = normalizeProvider(draft.draftProvider());
    const normalized = normalizeProvider(provider);
    draft.draftProvider.set(provider);
    if (previousProvider === normalized) return;

    const models = (this.runtime()?.models ?? []).filter(
      (m) =>
        m.modelKind !== AI_MODEL_KINDS.embedding &&
        normalizeProvider(m.provider) === normalized,
    );

    if (models.length > 0) {
      const currentLower = draft.draftModel().trim().toLowerCase();
      const chosen =
        models.find((m) => m.model.toLowerCase() === currentLower) ??
        models.find((m) => m.isConfiguredDefault) ??
        models.find((m) => m.isInstalledLocally) ??
        models.find((m) => m.isRecommended) ??
        models[0];

      draft.draftModel.set(chosen.model);
      draft.customModel.set('');
      this.applyCatalogPricing(draft, chosen);
      return;
    }

    const matchingVersion = this.agentDetail()?.versions.find(
      (v) => normalizeProvider(v.provider) === normalized && !!v.model.trim(),
    );
    if (matchingVersion) {
      draft.draftModel.set(matchingVersion.model);
      draft.customModel.set('');
      draft.draftInputPrice.set(String(matchingVersion.inputPricePer1kTokensUsd));
      draft.draftOutputPrice.set(String(matchingVersion.outputPricePer1kTokensUsd));
      return;
    }

    const providerStatus = this.runtime()?.providers.find(
      (p) => normalizeProvider(p.name) === normalized,
    );
    draft.draftModel.set(CUSTOM_MODEL_VALUE);
    draft.customModel.set(providerStatus?.defaultModel?.trim() ?? '');
  }

  onModelChange(model: string): void {
    const draft = this.draft();
    if (!draft) return;
    const prev = draft.draftModel();
    draft.draftModel.set(model);

    if (model === CUSTOM_MODEL_VALUE) {
      if (!draft.customModel().trim() && prev && prev !== CUSTOM_MODEL_VALUE) {
        draft.customModel.set(prev);
      }
      return;
    }

    const normalizedProvider = normalizeProvider(draft.draftProvider());
    const catalogMatch = this.runtime()?.models.find(
      (m) =>
        m.model.toLowerCase() === model.toLowerCase() &&
        (!normalizedProvider || normalizeProvider(m.provider) === normalizedProvider),
    );

    if (catalogMatch) {
      this.applyCatalogPricing(draft, catalogMatch);
      return;
    }

    const versionMatch = this.agentDetail()?.versions.find(
      (v) =>
        v.model === model &&
        (!normalizedProvider || normalizeProvider(v.provider) === normalizedProvider),
    );
    if (versionMatch) {
      draft.draftInputPrice.set(String(versionMatch.inputPricePer1kTokensUsd));
      draft.draftOutputPrice.set(String(versionMatch.outputPricePer1kTokensUsd));
    }
  }

  private applyCatalogPricing(draft: AgentDraft, model: AdminAiModelOptionDto): void {
    draft.draftInputPrice.set(String(model.inputPricePer1kTokensUsd));
    draft.draftOutputPrice.set(String(model.outputPricePer1kTokensUsd));
  }

  private ticket() {
    const owner = this.draft();
    return () => !this.destroy.destroyed && owner === this.draft();
  }

  async saveDraftVersion(): Promise<void> {
    const settings = this.generationSettings();
    const draft = this.draft();
    const model = this.effectiveDraftModel();
    const timeoutSeconds = this.timeoutSeconds();
    const inputPricePer1kTokensUsd = this.inputPrice();
    const outputPricePer1kTokensUsd = this.outputPrice();
    if (
      !settings ||
      !draft ||
      !model ||
      timeoutSeconds === null ||
      inputPricePer1kTokensUsd === null ||
      outputPricePer1kTokensUsd === null ||
      !this.enabledToolsValid() ||
      !this.languageOverridesValid()
    ) {
      return;
    }
    if (this.busy() || this.evaluatingVersionId()) return;
    const base = draft.base;
    const provider = draft.draftProvider().trim() || base.provider;
    const current = this.ticket();
    this.busy.set(true);
    this.feedbackMessage.set(null);
    try {
      const agentKey = this.selectedAgentKey();
      const payload = {
        provider,
        model,
        promptVersion: draft.draftPromptVersion().trim() || base.promptVersion,
        schemaVersion: base.schemaVersion,
        systemPromptTemplate: draft.draftTemplate(),
        enabledToolsJson: draft.draftEnabledTools().trim() || '[]',
        languageOverridesJson: draft.draftLanguageOverrides().trim() || '{}',
        ...settings,
        timeoutSeconds,
        inputPricePer1kTokensUsd,
        outputPricePer1kTokensUsd,
        notes: draft.draftNotes() || null,
      };

      const draftId = draft.editingDraftId();
      const saved = draftId
        ? await firstValueFrom(this.api.updateDraftVersion(agentKey, draftId, payload))
        : await firstValueFrom(this.api.createVersion(agentKey, payload));

      draft.editingDraftId.set(saved.id);
      if (!current()) return;
      this.feedbackTone.set('success');
      this.feedbackMessage.set(
        this.i18n.translate('notices.draft', {
          version: saved.version,
          prompt: saved.promptVersion,
        }),
      );
      this.selection.reload();
    } catch (err: unknown) {
      if (current()) this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  async runGoldenEval(v: AdminAgentVersionDto): Promise<void> {
    if (this.evaluatingVersionId() || this.busy()) return;
    const current = this.ticket();
    this.evaluatingVersionId.set(v.id);
    this.feedbackMessage.set(null);
    try {
      const result = await firstValueFrom(
        this.api.evaluateVersion(v.agentKey, v.id, this.pgTargetLanguage()),
      );
      if (!current()) return;
      this.latestEvalRun.set(result);
      this.feedbackTone.set(result.passed ? 'success' : 'error');
      this.feedbackMessage.set(
        result.passed
          ? this.i18n.translate('notices.passed', {
              passed: result.passedCases,
              total: result.totalCases,
              rate: Math.round(result.passRate * 100),
              version: v.version,
            })
          : this.i18n.translate('notices.failed', {
              passed: result.passedCases,
              total: result.totalCases,
            }),
      );
      this.selection.reload();
    } catch (err: unknown) {
      if (current()) this.showError(err);
    } finally {
      this.evaluatingVersionId.set(null);
    }
  }

  async publishVersion(v: AdminAgentVersionDto) {
    if (v.agentKey !== this.selectedAgentKey()) return;
    const draft = this.draft();
    return this.mutate(this.api.publishVersion(v.agentKey, v.id), (published) => {
      if (draft?.editingDraftId() === v.id) draft.editingDraftId.set(null);
      return this.i18n.translate('notices.published', {
        version: published.version,
        prompt: published.promptVersion,
        agent: published.agentKey,
      });
    });
  }

  rollbackAgent(agentKey: string, versionId: string | null) {
    return this.mutate(this.api.rollbackAgent(agentKey, versionId), (restored) =>
      this.i18n.translate('notices.rollback', {
        agent: agentKey,
        version: restored.version,
        prompt: restored.promptVersion,
      }),
    );
  }

  toggleAgent(agentKey: string, enabled: boolean) {
    return this.mutate(
      this.api.toggleAgent(agentKey, enabled),
      () =>
        agentKey +
        ' · ' +
        this.i18n.translate(enabled ? 'translations.enabled' : 'translations.disabled'),
    );
  }

  private async mutate<T>(request: Observable<T>, message: (result: T) => string) {
    if (this.busy() || this.evaluatingVersionId()) return;
    const current = this.ticket();
    this.busy.set(true);
    this.feedbackMessage.set(null);
    try {
      const result = await firstValueFrom(request);
      const text = message(result);
      if (this.destroy.destroyed) return;
      if (current()) {
        this.feedbackTone.set('success');
        this.feedbackMessage.set(text);
        this.selection.reload();
      } else {
        this.selection.agentsResource.reload();
      }
    } catch (error) {
      if (current()) this.showError(error);
    } finally {
      this.busy.set(false);
    }
  }

  evalTone(evalStatus: string): 'success' | 'danger' | 'neutral' {
    if (evalStatus === 'Passed') return 'success';
    if (evalStatus === 'Failed') return 'danger';
    return 'neutral';
  }

  private showError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedbackMessage.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
  }
}
