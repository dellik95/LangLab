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
import {
  AdminAgentEvalRunDto,
  AdminAgentVersionDto,
  AdminAiApiService,
} from './admin-ai-api.service';
import { AdminAiSelection } from './admin-ai-selection';

class AgentDraft {
  readonly editingDraftId = signal<string | null>(null);
  readonly draftModel = signal('');
  readonly draftPromptVersion = signal('');
  readonly draftTemperature = signal('');
  readonly draftMaxTokens = signal('');
  readonly draftNotes = signal('');
  readonly draftTemplate = signal('');
  readonly draftLanguageOverrides = signal('{}');

  constructor(
    readonly base: AdminAgentVersionDto,
    copy = false,
  ) {
    this.editingDraftId.set(!copy && base.status === 'Draft' ? base.id : null);
    this.draftModel.set(base.model);
    this.draftPromptVersion.set(
      copy ? `${base.agentKey}-v${base.version + 1}` : base.promptVersion,
    );
    this.draftTemperature.set(String(base.temperature));
    this.draftMaxTokens.set(String(base.maxOutputTokens));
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
  readonly selectedAgentKey = this.selection.selectedAgentKey;
  private readonly drafts = signal(new Map<string, AgentDraft>());
  readonly draft = computed(() => this.drafts().get(this.selectedAgentKey()));
  readonly modelSelectOptions = computed(() =>
    [...new Set(this.agentDetail()?.versions.map((v) => v.model))].map((value) => ({
      value,
      label: value,
    })),
  );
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
  readonly generationSettings = computed(() => {
    const temperature = this.temperature();
    const maxOutputTokens = this.outputTokens();
    return temperature === null || maxOutputTokens === null
      ? null
      : { temperature, maxOutputTokens };
  });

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

  private ticket() {
    const owner = this.draft();
    return () => !this.destroy.destroyed && owner === this.draft();
  }

  async saveDraftVersion(): Promise<void> {
    const settings = this.generationSettings();
    const draft = this.draft();
    if (!settings || !draft) return;
    const base = draft.base;
    const model = draft.draftModel();
    const config =
      model === base.model ? base : this.agentDetail()?.versions.find((v) => v.model === model);
    if (!config) return;
    if (this.busy() || this.evaluatingVersionId()) return;
    const current = this.ticket();
    this.busy.set(true);
    this.feedbackMessage.set(null);
    try {
      const agentKey = this.selectedAgentKey();
      const payload = {
        provider: config.provider,
        model,
        promptVersion: draft.draftPromptVersion().trim() || base.promptVersion,
        schemaVersion: base.schemaVersion,
        systemPromptTemplate: draft.draftTemplate(),
        enabledToolsJson: base.enabledToolsJson,
        languageOverridesJson: draft.draftLanguageOverrides() || '{}',
        ...settings,
        timeoutSeconds: base.timeoutSeconds,
        inputPricePer1kTokensUsd: config.inputPricePer1kTokensUsd,
        outputPricePer1kTokensUsd: config.outputPricePer1kTokensUsd,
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
