import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiIcon,
  UiStatCard,
} from '../../../shared/ui';
import {
  AI_MODEL_KINDS,
  AdminAiApiService,
  type AdminAiAgentSummaryDto,
  type AdminAiModelActionResultDto,
  type AdminAiModelOptionDto,
} from '../ai/admin-ai-api.service';
import { PendingRows } from '../pending-rows';
import { AddAiModelModal } from './add-ai-model-modal';
import type { SettingsFeedbackEvent } from './settings-config-tab';

@Component({
  selector: 'll-settings-ai-tab',
  imports: [
    AddAiModelModal,
    DecimalPipe,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiIcon,
    UiStatCard,
  ],
  template: `
    <div class="space-y-5">
      @if (aiRuntimeResource.error() || aiAgentsResource.error()) {
        <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
      }

      @if (aiRuntime(); as rt) {
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <ll-stat-card [value]="rt.activeProvider" [label]="'admin.aiActiveProviderKpi' | t" tone="primary">
            <ll-icon statIcon name="cloud-ai" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="rt.defaultModel" [label]="'admin.aiDefaultModelKpi' | t" tone="sky">
            <ll-icon statIcon name="cpu" [size]="20" />
          </ll-stat-card>
          <ll-stat-card
            [value]="rt.embeddingProvider + (rt.embeddingModel ? ' · ' + rt.embeddingModel : '')"
            [label]="'admin.aiEmbeddingKpi' | t"
            tone="success"
          >
            <ll-icon statIcon name="layers" [size]="20" />
          </ll-stat-card>
          <ll-stat-card
            [value]="'$' + (rt.defaultMonthlySpendCapUsd | number: '1.0-2' : formatLocale())"
            [label]="'admin.aiSpendCapKpi' | t"
            tone="warm"
          >
            <ll-icon statIcon name="shield" [size]="20" />
          </ll-stat-card>
        </div>

        <ll-card>
          <div class="space-y-4">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="cloud-ai" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'admin.aiProvidersTitle' | t }}
              </h2>
              <div class="flex flex-wrap items-center gap-1.5 text-xs">
                <ll-badge [tone]="rt.allowRequestModelOverride ? 'success' : 'warning'">
                  {{
                    (rt.allowRequestModelOverride
                      ? 'admin.aiModelOverrideAllowed'
                      : 'admin.aiModelOverrideLocked') | t
                  }}
                </ll-badge>
                <ll-badge [tone]="rt.enforceEuResidency ? 'success' : 'neutral'">
                  {{ 'admin.aiRegionLabel' | t }}: {{ rt.region || 'local' }}
                </ll-badge>
                <ll-badge tone="neutral">
                  {{ 'editor.agentTimeout' | t }}: {{ rt.timeoutSeconds }}s
                </ll-badge>
              </div>
            </div>

            <div class="grid gap-3 md:grid-cols-3">
              @for (p of rt.providers; track p.name) {
                <div
                  class="rounded-xl border p-3.5 space-y-2 text-xs"
                  [class]="
                    p.isActive
                      ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)]/25'
                      : 'border-[var(--color-border)]'
                  "
                >
                  <div class="flex items-center justify-between gap-2">
                    <span class="font-extrabold text-sm text-[var(--color-text-primary)]">{{ p.name }}</span>
                    <ll-badge [tone]="p.isActive ? 'success' : p.isConfigured ? 'sky' : 'neutral'" [dot]="true">
                      {{
                        (p.isActive
                          ? 'admin.aiProviderActiveBadge'
                          : p.isConfigured
                            ? 'admin.aiProviderConfiguredBadge'
                            : 'admin.aiProviderNotConfigured') | t
                      }}
                    </ll-badge>
                  </div>
                  <div class="space-y-1 text-[var(--color-text-secondary)]">
                    <div>
                      {{ 'admin.aiModel' | t }}:
                      <span class="font-mono font-semibold text-[var(--color-text-primary)]">{{ p.defaultModel || '—' }}</span>
                    </div>
                    @if (p.region) {
                      <div>{{ 'admin.aiRegionLabel' | t }}: {{ p.region }}</div>
                    }
                  </div>
                  <div class="flex flex-wrap gap-1 pt-1">
                    @if (p.isLocal) {
                      <ll-badge tone="success">{{ 'admin.aiModelLocalBadge' | t }}</ll-badge>
                    }
                    @if (p.reachable === true) {
                      <ll-badge tone="success">{{ 'admin.aiProviderReachable' | t }}</ll-badge>
                    } @else if (p.reachable === false) {
                      <ll-badge tone="danger">{{ 'admin.aiProviderUnreachable' | t }}</ll-badge>
                    }
                  </div>
                </div>
              }
            </div>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-3">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <div class="space-y-0.5">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="sparkles" [size]="17" class="text-[var(--color-primary)]" />
                  {{ 'admin.aiModelCatalogTitle' | t }}
                </h2>
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'admin.aiModelCatalogLiveHint' | t }}
                </p>
              </div>
              <div class="flex flex-wrap items-center gap-2">
                <ll-button
                  size="sm"
                  variant="secondary"
                  [disabled]="aiRuntimeResource.isLoading()"
                  (clicked)="aiRuntimeResource.reload()"
                >
                  <ll-icon name="refresh" [size]="14" />
                  {{ 'common.refresh' | t }}
                </ll-button>
                <ll-button size="sm" variant="primary" (clicked)="addModelOpen.set(true)">
                  <ll-icon name="plus" [size]="14" />
                  {{ 'admin.aiAddModelButton' | t }}
                </ll-button>
              </div>
            </div>

            <div class="flex flex-wrap items-center justify-between gap-2">
              <div class="flex flex-wrap gap-1.5">
                <button
                  type="button"
                  class="rounded-full px-2.5 py-1 text-xs font-semibold border transition-colors cursor-pointer"
                  [class]="
                    selectedModelProvider() === 'all'
                      ? 'border-[var(--color-primary)] bg-[var(--color-primary)] text-white'
                      : 'border-[var(--color-border)] text-[var(--color-text-secondary)]'
                  "
                  (click)="selectedModelProvider.set('all')"
                >
                  {{ 'common.all' | t }} ({{ rt.models.length }})
                </button>
                @for (p of rt.providers; track p.name) {
                  <button
                    type="button"
                    class="rounded-full px-2.5 py-1 text-xs font-semibold border transition-colors cursor-pointer"
                    [class]="
                      selectedModelProvider() === p.name
                        ? 'border-[var(--color-primary)] bg-[var(--color-primary)] text-white'
                        : 'border-[var(--color-border)] text-[var(--color-text-secondary)]'
                    "
                    (click)="selectedModelProvider.set(p.name)"
                  >
                    {{ p.name }}
                  </button>
                }
              </div>
              <div class="flex flex-wrap gap-1.5">
                <button
                  type="button"
                  class="rounded-full px-2.5 py-1 text-xs font-semibold border transition-colors cursor-pointer"
                  [class]="
                    selectedModelKind() === 'all'
                      ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)] text-[var(--color-primary)]'
                      : 'border-[var(--color-border)] text-[var(--color-text-secondary)]'
                  "
                  (click)="selectedModelKind.set('all')"
                >
                  {{ 'common.all' | t }}
                </button>
                <button
                  type="button"
                  class="rounded-full px-2.5 py-1 text-xs font-semibold border transition-colors cursor-pointer"
                  [class]="
                    selectedModelKind() === modelKinds.chat
                      ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)] text-[var(--color-primary)]'
                      : 'border-[var(--color-border)] text-[var(--color-text-secondary)]'
                  "
                  (click)="selectedModelKind.set(modelKinds.chat)"
                >
                  {{ 'admin.aiFilterChatModels' | t }}
                </button>
                <button
                  type="button"
                  class="rounded-full px-2.5 py-1 text-xs font-semibold border transition-colors cursor-pointer"
                  [class]="
                    selectedModelKind() === modelKinds.embedding
                      ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)] text-[var(--color-primary)]'
                      : 'border-[var(--color-border)] text-[var(--color-text-secondary)]'
                  "
                  (click)="selectedModelKind.set(modelKinds.embedding)"
                >
                  {{ 'admin.aiFilterEmbeddingModels' | t }}
                </button>
              </div>
            </div>

            <div class="overflow-x-auto">
              <table class="w-full text-xs">
                <caption class="sr-only">{{ 'admin.aiModelCatalogTitle' | t }}</caption>
                <thead>
                  <tr class="border-b border-[var(--color-border)] text-left text-[var(--color-text-secondary)]">
                    <th scope="col" class="py-2 pr-3">{{ 'admin.aiProvider' | t }}</th>
                    <th scope="col" class="py-2 pr-3">{{ 'admin.aiModel' | t }}</th>
                    <th scope="col" class="py-2 pr-3">{{ 'admin.aiModelDetailsColumn' | t }}</th>
                    <th scope="col" class="py-2 pr-3">{{ 'common.status' | t }}</th>
                    <th scope="col" class="py-2 text-right">{{ 'common.actions' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (m of filteredModels(); track m.provider + '::' + m.model) {
                    <tr class="border-b border-[var(--color-border)]/50">
                      <td class="py-2.5 pr-3 font-semibold">{{ m.provider }}</td>
                      <td class="py-2.5 pr-3">
                        <span class="font-mono font-bold text-[var(--color-text-primary)]">{{ m.model }}</span>
                        @if (m.label && m.label !== m.model) {
                          <span class="ml-1.5 text-[var(--color-text-muted)]">{{ m.label }}</span>
                        }
                      </td>
                      <td class="py-2.5 pr-3 text-[var(--color-text-secondary)]">
                        @if (m.sizeLabel || m.details) {
                          <span class="font-mono">
                            {{ m.sizeLabel }}{{ m.sizeLabel && m.details ? ' · ' : '' }}{{ m.details }}
                          </span>
                        } @else {
                          <span class="text-[var(--color-text-muted)]">—</span>
                        }
                      </td>
                      <td class="py-2.5 pr-3">
                        <div class="flex flex-wrap gap-1">
                          <ll-badge [tone]="m.modelKind === modelKinds.embedding ? 'sky' : 'neutral'">
                            {{ (m.modelKind === modelKinds.embedding ? 'admin.aiModelKindEmbedding' : 'admin.aiModelKindChat') | t }}
                          </ll-badge>
                          @if (m.isConfiguredDefault) {
                            <ll-badge tone="primary">{{ 'admin.aiModelDefaultBadge' | t }}</ll-badge>
                          }
                          @if (m.isConfiguredEmbedding) {
                            <ll-badge tone="warm">{{ 'admin.aiModelActiveEmbeddingBadge' | t }}</ll-badge>
                          }
                          @if (m.isInstalledLocally) {
                            <ll-badge tone="success">{{ 'admin.aiModelLocalBadge' | t }}</ll-badge>
                          }
                        </div>
                      </td>
                      <td class="py-2.5 text-right">
                        <div class="inline-flex items-center gap-1.5">
                          @if (m.canActivate) {
                            <ll-button
                              size="sm"
                              variant="secondary"
                              [disabled]="pending.has(modelKey(m))"
                              (clicked)="activateModel(m)"
                            >
                              <ll-icon name="check" [size]="13" />
                              {{ 'admin.aiUseModelButton' | t }}
                            </ll-button>
                          }
                          @if (m.canDelete) {
                            <ll-button
                              size="sm"
                              variant="danger"
                              [disabled]="pending.has(modelKey(m))"
                              (clicked)="confirmDeleteModel.set(m)"
                            >
                              <ll-icon name="trash" [size]="13" />
                              {{ 'common.delete' | t }}
                            </ll-button>
                          }
                          @if (!m.canActivate && !m.canDelete) {
                            <span class="text-[var(--color-text-muted)]">—</span>
                          }
                        </div>
                      </td>
                    </tr>
                  } @empty {
                    <tr>
                      <td colspan="5" class="py-8 text-center">
                        <div class="mx-auto max-w-md space-y-2">
                          <p class="text-sm font-semibold text-[var(--color-text-primary)]">
                            {{ 'admin.aiModelCatalogEmptyTitle' | t }}
                          </p>
                          <p class="text-xs text-[var(--color-text-secondary)]">
                            {{ 'admin.aiModelCatalogEmptyHint' | t }}
                          </p>
                        </div>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </div>
        </ll-card>

        @if (addModelOpen()) {
          <ll-add-ai-model-modal
            [runtime]="rt"
            (completed)="onModelAdded($event)"
            (closed)="addModelOpen.set(false)"
          />
        }
      }

      <ll-confirm-dialog
        [open]="confirmDeleteModel() !== null"
        [title]="'admin.aiDeleteModelConfirmTitle' | t"
        [message]="deleteConfirmMessage()"
        [confirmLabel]="'common.delete' | t"
        [destructive]="true"
        [loading]="deletingModel()"
        (confirmed)="deleteConfirmedModel()"
        (cancelled)="confirmDeleteModel.set(null)"
      />

      <ll-card>
        <div class="space-y-3">
          <div class="flex flex-wrap items-center justify-between gap-2">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="bot" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'admin.aiAgentsConfigTitle' | t }}
            </h2>
            <a
              routerLink="/admin/ai"
              [queryParams]="{ tab: 'agents' }"
              class="inline-flex items-center gap-1 text-xs font-semibold text-[var(--color-primary)] hover:underline"
            >
              {{ 'admin.settingsOpenAiConsole' | t }}
              <ll-icon name="arrow-right" [size]="13" />
            </a>
          </div>

          <div class="overflow-x-auto">
            <table class="w-full text-xs">
              <caption class="sr-only">{{ 'admin.aiAgentsConfigTitle' | t }}</caption>
              <thead>
                <tr class="border-b border-[var(--color-border)] text-left text-[var(--color-text-secondary)]">
                  <th scope="col" class="py-2 pr-3">{{ 'admin.aiAgent' | t }}</th>
                  <th scope="col" class="py-2 pr-3">{{ 'admin.aiProvider' | t }} / {{ 'admin.aiModel' | t }}</th>
                  <th scope="col" class="py-2 pr-3">{{ 'admin.aiTemperature' | t }} / {{ 'admin.aiMaxTokens' | t }}</th>
                  <th scope="col" class="py-2 pr-3">{{ 'common.status' | t }}</th>
                  <th scope="col" class="py-2 text-right">{{ 'common.actions' | t }}</th>
                </tr>
              </thead>
              <tbody>
                @for (agent of aiAgents(); track agent.agentKey) {
                  <tr class="border-b border-[var(--color-border)]/50">
                    <td class="py-2.5 pr-3">
                      <span class="font-mono font-bold text-[var(--color-text-primary)]">{{ agent.agentKey }}</span>
                      <span class="ml-1.5 text-[var(--color-text-muted)]">v{{ agent.activeVersion }}</span>
                    </td>
                    <td class="py-2.5 pr-3 font-mono">
                      {{ agent.provider }} / <strong>{{ agent.model }}</strong>
                    </td>
                    <td class="py-2.5 pr-3 text-[var(--color-text-secondary)]">
                      T={{ agent.temperature }} · {{ agent.maxOutputTokens }} tok · {{ agent.timeoutSeconds }}s
                    </td>
                    <td class="py-2.5 pr-3">
                      <div class="flex flex-wrap items-center gap-1.5">
                        <ll-badge [tone]="agent.isEnabled ? 'success' : 'neutral'" [dot]="true">
                          {{ (agent.isEnabled ? 'admin.aiEnabled' : 'admin.aiDisabled') | t }}
                        </ll-badge>
                        <ll-badge
                          [tone]="agent.evalStatus === 'Passed' ? 'success' : agent.evalStatus === 'Failed' ? 'danger' : 'neutral'"
                        >
                          {{ agent.evalStatus }}
                        </ll-badge>
                      </div>
                    </td>
                    <td class="py-2.5 text-right">
                      <div class="inline-flex items-center gap-1.5">
                        <ll-button
                          size="sm"
                          [variant]="agent.isEnabled ? 'secondary' : 'primary'"
                          [disabled]="pending.has('agent:' + agent.agentKey)"
                          (clicked)="toggleAiAgent(agent)"
                        >
                          {{ (agent.isEnabled ? 'admin.aiDisable' : 'admin.aiEnable') | t }}
                        </ll-button>
                        <a
                          routerLink="/admin/ai"
                          [queryParams]="{ tab: 'playground', agent: agent.agentKey }"
                          class="inline-flex items-center gap-1 rounded-xl border border-[var(--color-border)] px-2.5 py-1.5 text-xs font-semibold text-[var(--color-text-primary)] hover:border-[var(--color-primary)] hover:text-[var(--color-primary)] transition-colors"
                        >
                          <ll-icon name="sliders" [size]="13" />
                          {{ 'admin.aiConfigureAndTest' | t }}
                        </a>
                      </div>
                    </td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="5" class="py-6 text-center text-[var(--color-text-muted)]">
                      {{ 'common.noResults' | t }}
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      </ll-card>
    </div>
  `,
})
export class SettingsAiTab {
  private readonly i18n = inject(I18nStore);
  private readonly aiApi = inject(AdminAiApiService);

  readonly feedback = output<SettingsFeedbackEvent>();

  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly modelKinds = AI_MODEL_KINDS;
  protected readonly pending = new PendingRows();
  protected readonly selectedModelProvider = signal('all');
  protected readonly selectedModelKind = signal<'all' | 'chat' | 'embedding'>('all');
  protected readonly addModelOpen = signal(false);
  protected readonly confirmDeleteModel = signal<AdminAiModelOptionDto | null>(null);
  protected readonly deletingModel = signal(false);

  protected readonly aiRuntimeResource = rxResource({
    stream: () => this.aiApi.getRuntimeConfig(),
  });
  protected readonly aiAgentsResource = rxResource({
    stream: () => this.aiApi.listAgents(),
  });

  protected readonly aiRuntime = computed(() =>
    this.aiRuntimeResource.hasValue() ? this.aiRuntimeResource.value() : null,
  );
  protected readonly aiAgents = computed(() =>
    this.aiAgentsResource.hasValue() ? this.aiAgentsResource.value() : [],
  );
  protected readonly filteredModels = computed(() => {
    const models = this.aiRuntime()?.models ?? [];
    const provider = this.selectedModelProvider();
    const kind = this.selectedModelKind();
    return models.filter(
      (m) =>
        (provider === 'all' || m.provider === provider) &&
        (kind === 'all' || m.modelKind === kind),
    );
  });
  protected readonly deleteConfirmMessage = computed(() => {
    const target = this.confirmDeleteModel();
    return target
      ? this.i18n.translate('admin.aiDeleteModelConfirmMessage', { model: target.model })
      : '';
  });

  reload(): void {
    this.aiRuntimeResource.reload();
    this.aiAgentsResource.reload();
  }

  protected modelKey(model: AdminAiModelOptionDto): string {
    return `model:${model.provider}::${model.model}`;
  }

  protected onModelAdded(result: AdminAiModelActionResultDto): void {
    this.addModelOpen.set(false);
    this.aiRuntimeResource.reload();
    this.feedback.emit({
      tone: 'success',
      message: result.message,
    });
  }

  protected async activateModel(model: AdminAiModelOptionDto): Promise<void> {
    const key = this.modelKey(model);
    if (!this.pending.start(key)) return;
    this.feedback.emit({ tone: 'info', message: null });
    try {
      await firstValueFrom(
        this.aiApi.setDefaultAiModel({ provider: model.provider, model: model.model }),
      );
      this.aiRuntimeResource.reload();
      this.feedback.emit({
        tone: 'success',
        message: this.i18n.translate('admin.aiModelActivatedSuccess', { model: model.model }),
      });
    } catch (err: unknown) {
      this.feedback.emit({
        tone: 'error',
        message: extractApiError(err, this.i18n.translate('common.errorGeneric')),
      });
    } finally {
      this.pending.finish(key);
    }
  }

  protected async deleteConfirmedModel(): Promise<void> {
    const target = this.confirmDeleteModel();
    if (!target || this.deletingModel()) return;
    this.deletingModel.set(true);
    this.feedback.emit({ tone: 'info', message: null });
    try {
      const result = await firstValueFrom(this.aiApi.deleteOllamaModel(target.model));
      this.confirmDeleteModel.set(null);
      this.aiRuntimeResource.reload();
      this.feedback.emit({
        tone: 'success',
        message: result.message,
      });
    } catch (err: unknown) {
      this.feedback.emit({
        tone: 'error',
        message: extractApiError(err, this.i18n.translate('common.errorGeneric')),
      });
    } finally {
      this.deletingModel.set(false);
    }
  }

  protected async toggleAiAgent(agent: AdminAiAgentSummaryDto): Promise<void> {
    const key = `agent:${agent.agentKey}`;
    if (!this.pending.start(key)) return;
    this.feedback.emit({ tone: 'info', message: null });
    try {
      const next = !agent.isEnabled;
      await firstValueFrom(this.aiApi.toggleAgent(agent.agentKey, next));
      this.aiAgentsResource.reload();
      this.feedback.emit({
        tone: 'success',
        message: `${agent.agentKey} · ${this.i18n.translate(next ? 'translations.enabled' : 'translations.disabled')}`,
      });
    } catch (err: unknown) {
      this.feedback.emit({
        tone: 'error',
        message: extractApiError(err, this.i18n.translate('common.errorGeneric')),
      });
    } finally {
      this.pending.finish(key);
    }
  }
}
