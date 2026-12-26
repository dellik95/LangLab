import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  type DependencyStatus,
  type FeatureFlagDto,
  type SystemSettingDto,
  SystemOperationsApiService,
} from '../../../core/admin/system-operations-api.service';
import { extractApiError, normalizeHttpError } from '../../../core/api/api-error.model';
import { BillingApiService, type InvoiceDto } from '../../../core/billing/billing-api.service';
import { InvoiceDownload } from '../../../core/billing/invoice-download';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  type BadgeTone,
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiCheckbox,
  UiConfirmDialog,
  UiField,
  UiIcon,
  UiInput,
  UiModal,
  UiPageHeader,
  UiStatCard,
  type UiTabItem,
  UiTabs,
} from '../../../shared/ui';
import {
  type AdminAiAgentSummaryDto,
  AdminAiApiService,
} from '../ai/admin-ai-api.service';
import { PendingRows } from '../pending-rows';
import { acceptsSetting, type SettingDraft } from '../system-ops/setting-draft';

const VALID_TABS = new Set(['config', 'ai', 'billing']);

@Component({
  selector: 'll-admin-settings-page',
  imports: [
    DatePipe,
    DecimalPipe,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiCheckbox,
    UiConfirmDialog,
    UiField,
    UiIcon,
    UiInput,
    UiModal,
    UiPageHeader,
    UiStatCard,
    UiTabs,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'nav.adminSettings' | t"
        [subtitle]="'admin.settingsHubSubtitle' | t"
      >
        <ll-icon headerIcon name="settings" [size]="22" />
        <div headerActions class="flex items-center gap-2">
          <a
            routerLink="/admin/ai"
            [queryParams]="{ tab: 'playground' }"
            class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-1.5 text-xs font-semibold text-[var(--color-text-primary)] hover:border-[var(--color-primary)] transition-colors"
          >
            <ll-icon name="terminal" [size]="14" />
            {{ 'admin.aiPlaygroundTitle' | t }}
          </a>
          <ll-button variant="secondary" size="sm" (clicked)="reloadActiveTab()">
            <ll-icon name="refresh" [size]="15" />
            {{ 'common.refresh' | t }}
          </ll-button>
        </div>
      </ll-page-header>

      @if (download.failed()) {
        <ll-alert tone="error" [message]="'billing.invoiceDownloadError' | t" />
      }
      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <ll-tabs
        [ariaLabel]="'nav.adminSettings' | t"
        [items]="tabs()"
        [activeId]="activeTab()"
        (activeIdChange)="selectTab($event)"
      >
        <!-- TAB 1: PLATFORM CONFIGURATION & FEATURE FLAGS -->
        @if (activeTab() === 'config') {
          <div class="space-y-5">
            @if (health(); as h) {
              <ll-card>
                <div class="flex flex-wrap items-center justify-between gap-3">
                  <div class="flex flex-wrap items-center gap-2">
                    <span class="text-xs font-extrabold uppercase tracking-wide text-[var(--color-text-secondary)] flex items-center gap-1.5">
                      <ll-icon name="activity" [size]="14" class="text-[var(--color-primary)]" />
                      {{ 'controls.deps' | t }}
                    </span>
                    @for (dep of h.dependencies; track dep.name) {
                      <ll-badge [tone]="healthTones[dep.status]" [dot]="true">
                        {{ dep.name }} · {{ dep.status }}
                      </ll-badge>
                    }
                  </div>
                  <a
                    routerLink="/admin/system-ops"
                    class="inline-flex items-center gap-1 text-xs font-semibold text-[var(--color-primary)] hover:underline"
                  >
                    {{ 'admin.settingsOpenSystemOps' | t }}
                    <ll-icon name="arrow-right" [size]="13" />
                  </a>
                </div>
              </ll-card>
            }

            <div class="grid gap-5 lg:grid-cols-12">
              <!-- Versioned System Settings -->
              <div class="lg:col-span-7">
                <ll-card>
                  <div class="space-y-4">
                    <div class="flex flex-wrap items-center justify-between gap-3">
                      <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                        <ll-icon name="settings" [size]="17" class="text-[var(--color-primary)]" />
                        {{ 'm4.systemSettingsTitle' | t }}
                      </h2>
                      <div class="w-full sm:w-56">
                        <ll-input
                          size="sm"
                          icon="search"
                          [(value)]="settingsQuery"
                          [placeholder]="'admin.settingsSearchPlaceholder' | t"
                        />
                      </div>
                    </div>

                    @if (settingCategories().length > 1) {
                      <div class="flex flex-wrap gap-1.5">
                        <button
                          type="button"
                          class="rounded-full px-2.5 py-1 text-xs font-semibold border transition-colors cursor-pointer"
                          [class]="
                            selectedCategory() === 'all'
                              ? 'border-[var(--color-primary)] bg-[var(--color-primary)] text-white'
                              : 'border-[var(--color-border)] text-[var(--color-text-secondary)] hover:border-[var(--color-primary)]'
                          "
                          (click)="selectedCategory.set('all')"
                        >
                          {{ 'common.all' | t }} ({{ settings().length }})
                        </button>
                        @for (cat of settingCategories(); track cat) {
                          <button
                            type="button"
                            class="rounded-full px-2.5 py-1 text-xs font-semibold border transition-colors cursor-pointer"
                            [class]="
                              selectedCategory() === cat
                                ? 'border-[var(--color-primary)] bg-[var(--color-primary)] text-white'
                                : 'border-[var(--color-border)] text-[var(--color-text-secondary)] hover:border-[var(--color-primary)]'
                            "
                            (click)="selectedCategory.set(cat)"
                          >
                            {{ cat }}
                          </button>
                        }
                      </div>
                    }

                    @if (settingsResource.error()) {
                      <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
                    } @else {
                      <div class="space-y-2.5">
                        @for (setting of filteredSettings(); track setting.key) {
                          <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2 text-xs">
                            <div class="flex flex-wrap items-center justify-between gap-2">
                              <div class="flex flex-wrap items-center gap-1.5 min-w-0">
                                <span class="font-mono font-bold text-[var(--color-text-primary)] break-all">{{ setting.key }}</span>
                                <ll-badge tone="neutral">{{ setting.category }}</ll-badge>
                              </div>
                              <div class="flex items-center gap-1.5 shrink-0">
                                @if (setting.isSecret) {
                                  <ll-badge tone="warning">{{ 'controls.secret' | t }}</ll-badge>
                                }
                                <ll-badge tone="neutral">v{{ setting.version }}</ll-badge>
                              </div>
                            </div>
                            <div class="flex items-center justify-between gap-2">
                              <span class="font-mono text-[var(--color-text-secondary)] truncate">
                                {{ setting.isSecret ? '••••••••' : (setting.displayValue || '—') }}
                              </span>
                              <ll-button
                                size="sm"
                                variant="secondary"
                                [disabled]="pending.has(setting.key)"
                                (clicked)="openSettingModal(setting)"
                              >
                                <ll-icon name="edit" [size]="13" />
                                {{ 'common.edit' | t }}
                              </ll-button>
                            </div>
                          </div>
                        } @empty {
                          <p class="py-6 text-center text-xs text-[var(--color-text-muted)]">
                            {{
                              (settings().length === 0
                                ? 'admin.settingsDeploymentManagedEmpty'
                                : 'common.noResults') | t
                            }}
                          </p>
                        }
                      </div>
                    }
                  </div>
                </ll-card>
              </div>

              <!-- Platform Feature Flags -->
              <div class="lg:col-span-5">
                <ll-card>
                  <div class="space-y-4">
                    <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                      <ll-icon name="sliders" [size]="17" class="text-[var(--color-primary)]" />
                      {{ 'm4.featureFlagsTitle' | t }}
                    </h2>
                    @if (flagsResource.error()) {
                      <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
                    } @else {
                      <div class="space-y-2.5">
                        @for (flag of flags(); track flag.key) {
                          <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2">
                            <div class="flex items-start justify-between gap-2">
                              <div class="min-w-0">
                                <div class="font-mono text-xs font-bold text-[var(--color-text-primary)] break-all">{{ flag.key }}</div>
                                <p class="text-xs text-[var(--color-text-secondary)] mt-0.5">{{ flag.description }}</p>
                              </div>
                              <div class="flex items-center gap-1 shrink-0">
                                @if (flag.targetLanguage) {
                                  <ll-badge tone="sky">{{ flag.targetLanguage }}</ll-badge>
                                }
                                <ll-badge tone="neutral">v{{ flag.version }}</ll-badge>
                              </div>
                            </div>
                            <ll-checkbox
                              variant="switch"
                              size="sm"
                              [checked]="flag.enabled"
                              [disabled]="pending.has(flag.key)"
                              [label]="(flag.enabled ? 'translations.enabled' : 'translations.disabled') | t"
                              (checkedChange)="toggleFlag(flag, $event)"
                            />
                          </div>
                        } @empty {
                          <p class="py-6 text-center text-xs text-[var(--color-text-muted)]">
                            {{ 'common.noResults' | t }}
                          </p>
                        }
                      </div>
                    }
                  </div>
                </ll-card>
              </div>
            </div>
          </div>
        }

        <!-- TAB 2: AI PROVIDERS, MODELS & AGENTS -->
        @if (activeTab() === 'ai') {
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

              <!-- Runtime Policies & Provider Status -->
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

                  <div class="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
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

              <!-- Model Catalog -->
              <ll-card>
                <div class="space-y-3">
                  <div class="flex flex-wrap items-center justify-between gap-2">
                    <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                      <ll-icon name="sparkles" [size]="17" class="text-[var(--color-primary)]" />
                      {{ 'admin.aiModelCatalogTitle' | t }}
                    </h2>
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
                  </div>

                  <div class="overflow-x-auto">
                    <table class="w-full text-xs">
                      <caption class="sr-only">{{ 'admin.aiModelCatalogTitle' | t }}</caption>
                      <thead>
                        <tr class="border-b border-[var(--color-border)] text-left text-[var(--color-text-secondary)]">
                          <th scope="col" class="py-2 pr-3">{{ 'admin.aiProvider' | t }}</th>
                          <th scope="col" class="py-2 pr-3">{{ 'admin.aiModel' | t }}</th>
                          <th scope="col" class="py-2 pr-3">{{ 'admin.aiPricingColumn' | t }}</th>
                          <th scope="col" class="py-2">{{ 'common.status' | t }}</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (m of filteredModels(); track m.provider + '::' + m.model) {
                          <tr class="border-b border-[var(--color-border)]/50">
                            <td class="py-2 pr-3 font-semibold">{{ m.provider }}</td>
                            <td class="py-2 pr-3">
                              <span class="font-mono font-bold text-[var(--color-text-primary)]">{{ m.model }}</span>
                              @if (m.label && m.label !== m.model) {
                                <span class="ml-1.5 text-[var(--color-text-muted)]">{{ m.label }}</span>
                              }
                            </td>
                            <td class="py-2 pr-3 font-mono text-[var(--color-text-secondary)]">
                              @if (m.inputPricePer1kTokensUsd === 0 && m.outputPricePer1kTokensUsd === 0) {
                                {{ 'admin.aiFreeLocalPricing' | t }}
                              } @else {
                                \${{ m.inputPricePer1kTokensUsd | number: '1.4-5' : formatLocale() }} / \${{ m.outputPricePer1kTokensUsd | number: '1.4-5' : formatLocale() }}
                              }
                            </td>
                            <td class="py-2">
                              <div class="flex flex-wrap gap-1">
                                @if (m.isConfiguredDefault) {
                                  <ll-badge tone="primary">{{ 'admin.aiModelDefaultBadge' | t }}</ll-badge>
                                }
                                @if (m.isInstalledLocally) {
                                  <ll-badge tone="success">{{ 'admin.aiModelLocalBadge' | t }}</ll-badge>
                                }
                                @if (m.isRecommended) {
                                  <ll-badge tone="sky">{{ 'admin.aiModelRecommendedBadge' | t }}</ll-badge>
                                }
                              </div>
                            </td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                </div>
              </ll-card>
            }

            <!-- AI Agents Matrix -->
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
                              <ll-badge [tone]="agent.evalStatus === 'Passed' ? 'success' : agent.evalStatus === 'Failed' ? 'danger' : 'neutral'">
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
        }

        <!-- TAB 3: BILLING & PLANS -->
        @if (activeTab() === 'billing') {
          <div class="space-y-5">
            @if (billingResource.error()) {
              <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
            } @else if (overview(); as data) {
              <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
                <ll-stat-card [value]="data.paymentProvider.toUpperCase()" [label]="'admin.billingProviderKpi' | t" tone="primary">
                  <ll-icon statIcon name="credit-card" [size]="20" />
                </ll-stat-card>
                <ll-stat-card [value]="data.totalActiveSubscriptions" [label]="'admin.billingActiveSubsKpi' | t" tone="success">
                  <ll-icon statIcon name="users" [size]="20" />
                </ll-stat-card>
                <ll-stat-card [value]="revenue()" [label]="'admin.billingRevenueKpi' | t" tone="sky">
                  <ll-icon statIcon name="trending-up" [size]="20" />
                </ll-stat-card>
                <ll-stat-card [value]="data.recentInvoices.length" [label]="'billing.invoicesTitle' | t" tone="warm">
                  <ll-icon statIcon name="file-text" [size]="20" />
                </ll-stat-card>
              </div>

              <!-- Plans Catalog -->
              <ll-card>
                <div class="space-y-3">
                  <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                    <ll-icon name="layers" [size]="17" class="text-[var(--color-primary)]" />
                    {{ 'admin.billingPlansTitle' | t }}
                  </h2>
                  <div class="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
                    @for (plan of data.plans; track plan.id) {
                      <div class="rounded-xl border border-[var(--color-border)] p-4 space-y-2">
                        <div class="flex items-center justify-between">
                          <span class="font-extrabold text-sm">{{ plan.name }}</span>
                          <ll-badge tone="primary">{{ plan.code }}</ll-badge>
                        </div>
                        <div class="text-xl font-extrabold text-[var(--color-text-primary)]">
                          @if (plan.requiresQuote) {
                            {{ 'pricing.byAgreement' | t }}
                          } @else {
                            {{ amount(plan.monthlyPriceCents, plan.currency) }}<span class="text-xs font-normal text-[var(--color-text-secondary)]">{{ 'pricing.monthly' | t }}</span>
                            · {{ amount(plan.annualPriceCents, plan.currency) }}<span class="text-xs font-normal text-[var(--color-text-secondary)]">{{ 'pricing.annual' | t }}</span>
                          }
                        </div>
                        <div class="flex flex-wrap gap-1 pt-1">
                          @for (f of plan.features; track f) {
                            <ll-badge tone="neutral">{{ f }}</ll-badge>
                          }
                        </div>
                      </div>
                    }
                  </div>
                </div>
              </ll-card>

              <!-- Recent Invoices & Refunds -->
              <ll-card>
                <div class="space-y-3">
                  <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                    <ll-icon name="file-text" [size]="17" class="text-[var(--color-primary)]" />
                    {{ 'admin.billingRecentInvoicesTitle' | t }}
                  </h2>

                  <div class="overflow-x-auto">
                    <table class="w-full text-xs">
                      <caption class="sr-only">{{ 'admin.billingRecentInvoicesTitle' | t }}</caption>
                      <thead>
                        <tr class="border-b border-[var(--color-border)] text-left text-[var(--color-text-secondary)]">
                          <th scope="col" class="py-2 pr-3">#</th>
                          <th scope="col" class="py-2 pr-3">{{ 'billing.invoiceKind' | t }}</th>
                          <th scope="col" class="py-2 pr-3">{{ 'controls.customer' | t }}</th>
                          <th scope="col" class="py-2 pr-3">{{ 'controls.country' | t }} / {{ 'controls.vat' | t }}</th>
                          <th scope="col" class="py-2 pr-3 text-right">{{ 'controls.total' | t }}</th>
                          <th scope="col" class="py-2 pr-3">{{ 'common.status' | t }}</th>
                          <th scope="col" class="py-2 pr-3">{{ 'controls.issued' | t }}</th>
                          <th scope="col" class="py-2 text-right">{{ 'common.actions' | t }}</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (inv of data.recentInvoices; track inv.id) {
                          <tr class="border-b border-[var(--color-border)]/50">
                            <td class="py-2.5 pr-3 font-mono font-semibold">{{ inv.invoiceNumber }}</td>
                            <td class="py-2.5 pr-3">
                              <ll-badge [tone]="inv.kind === 'CreditNote' ? 'warning' : 'neutral'">{{ inv.kind }}</ll-badge>
                            </td>
                            <td class="py-2.5 pr-3">{{ inv.customerName }}</td>
                            <td class="py-2.5 pr-3">{{ inv.countryCode }} ({{ inv.vatRatePercent }}%)</td>
                            <td class="py-2.5 pr-3 text-right font-mono font-bold">{{ amount(inv.totalCents, inv.currency) }}</td>
                            <td class="py-2.5 pr-3">
                              <ll-badge [tone]="inv.status === 'Paid' ? 'success' : 'neutral'" [dot]="true">{{ inv.status }}</ll-badge>
                            </td>
                            <td class="py-2.5 pr-3 text-[var(--color-text-muted)]">{{ inv.issuedAtUtc | date: 'short' : undefined : formatLocale() }}</td>
                            <td class="py-2.5 text-right">
                              <div class="inline-flex items-center gap-1.5">
                                <ll-button size="sm" variant="secondary" [disabled]="!!download.busy()" (clicked)="download.save(inv)">
                                  <ll-icon name="download" [size]="13" />
                                  PDF
                                </ll-button>
                                @if (inv.kind === 'Invoice' && inv.status === 'Paid') {
                                  <ll-button size="sm" variant="danger" [loading]="refundingId() === inv.id" (clicked)="invoiceToRefund.set(inv)">
                                    <ll-icon name="rotate-ccw" [size]="13" />
                                    {{ 'admin.billingRefundBtn' | t }}
                                  </ll-button>
                                }
                              </div>
                            </td>
                          </tr>
                        } @empty {
                          <tr>
                            <td colspan="8" class="py-6 text-center text-[var(--color-text-muted)]">
                              {{ 'billing.noInvoicesYet' | t }}
                            </td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                </div>
              </ll-card>
            }
          </div>
        }
      </ll-tabs>

      <!-- Edit System Setting Modal -->
      @if (editingSetting(); as setting) {
        <ll-modal labelledBy="settings-edit-modal-title" [busy]="pending.has(setting.key)" (dismissed)="closeSettingModal()">
          <form class="space-y-4" (submit)="saveSettingModal($event, setting)" novalidate>
            <div class="flex items-center justify-between gap-2">
              <h2 id="settings-edit-modal-title" class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2 min-w-0">
                <ll-icon name="settings" [size]="17" class="text-[var(--color-primary)] shrink-0" />
                <span class="font-mono truncate">{{ setting.key }}</span>
              </h2>
              <ll-button variant="ghost" size="sm" [disabled]="pending.has(setting.key)" (clicked)="closeSettingModal()">
                <ll-icon name="x" [size]="15" />
              </ll-button>
            </div>
            <ll-field [label]="setting.key" fieldId="settings-edit-value">
              <ll-input
                inputId="settings-edit-value"
                [type]="setting.isSecret ? 'password' : 'text'"
                [value]="settingDraftValue(setting)"
                [disabled]="pending.has(setting.key)"
                (valueChange)="setDraftValue(setting, $event)"
              />
            </ll-field>
            <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
              <ll-button variant="secondary" [disabled]="pending.has(setting.key)" (clicked)="closeSettingModal()">
                {{ 'common.cancel' | t }}
              </ll-button>
              <ll-button type="submit" variant="primary" [loading]="pending.has(setting.key)" [disabled]="!hasDraft(setting.key)">
                {{ 'common.save' | t }}
              </ll-button>
            </div>
          </form>
        </ll-modal>
      }

      <ll-confirm-dialog
        [open]="invoiceToRefund() !== null"
        [title]="'admin.confirmActionTitle' | t"
        [message]="refundMessage()"
        [confirmLabel]="'admin.billingRefundBtn' | t"
        [cancelLabel]="'common.cancel' | t"
        [loading]="refundingId() !== null"
        (confirmed)="confirmRefund()"
        (cancelled)="invoiceToRefund.set(null)"
      />
    </section>
  `,
})
export class AdminSettingsPage {
  private readonly i18n = inject(I18nStore);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly systemOperationsApi = inject(SystemOperationsApiService);
  private readonly aiApi = inject(AdminAiApiService);
  private readonly billingApi = inject(BillingApiService);

  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly download = new InvoiceDownload();
  protected readonly pending = new PendingRows();

  protected readonly healthTones: Readonly<Record<DependencyStatus, BadgeTone>> = {
    Healthy: 'success',
    Degraded: 'warning',
    Unavailable: 'danger',
    Disabled: 'neutral',
    Unconfigured: 'warning',
    Configured: 'sky',
  };

  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  protected readonly activeTab = computed(() => {
    const raw = this.params().get('tab');
    return raw && VALID_TABS.has(raw) ? raw : 'config';
  });

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'config', label: this.i18n.translate('admin.settingsTabConfig'), iconName: 'sliders' },
    { id: 'ai', label: this.i18n.translate('admin.settingsTabAi'), iconName: 'cpu' },
    { id: 'billing', label: this.i18n.translate('admin.settingsTabBilling'), iconName: 'credit-card' },
  ]);

  protected readonly settingsQuery = signal('');
  protected readonly selectedCategory = signal('all');
  protected readonly selectedModelProvider = signal('all');
  protected readonly editingSetting = signal<SystemSettingDto | null>(null);
  protected readonly invoiceToRefund = signal<InvoiceDto | null>(null);
  protected readonly refundingId = signal<string | null>(null);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  private readonly drafts = signal(new Map<string, SettingDraft>());

  protected readonly healthResource = rxResource({
    params: () => (this.activeTab() === 'config' ? true : undefined),
    stream: () => this.systemOperationsApi.getSystemHealth(),
  });
  protected readonly settingsResource = rxResource({
    params: () => (this.activeTab() === 'config' ? true : undefined),
    stream: () => this.systemOperationsApi.listSystemSettings(),
  });
  protected readonly flagsResource = rxResource({
    params: () => (this.activeTab() === 'config' ? true : undefined),
    stream: () => this.systemOperationsApi.listFeatureFlags(),
  });
  protected readonly aiRuntimeResource = rxResource({
    params: () => (this.activeTab() === 'ai' ? true : undefined),
    stream: () => this.aiApi.getRuntimeConfig(),
  });
  protected readonly aiAgentsResource = rxResource({
    params: () => (this.activeTab() === 'ai' ? true : undefined),
    stream: () => this.aiApi.listAgents(),
  });
  protected readonly billingResource = rxResource({
    params: () => (this.activeTab() === 'billing' ? true : undefined),
    stream: () => this.billingApi.getAdminBillingOverview(),
  });

  protected readonly health = computed(() => (this.healthResource.hasValue() ? this.healthResource.value() : null));
  protected readonly settings = computed(() => (this.settingsResource.hasValue() ? this.settingsResource.value() : []));
  protected readonly flags = computed(() => (this.flagsResource.hasValue() ? this.flagsResource.value() : []));
  protected readonly aiRuntime = computed(() => (this.aiRuntimeResource.hasValue() ? this.aiRuntimeResource.value() : null));
  protected readonly aiAgents = computed(() => (this.aiAgentsResource.hasValue() ? this.aiAgentsResource.value() : []));
  protected readonly overview = computed(() => (this.billingResource.hasValue() ? this.billingResource.value() : null));

  protected readonly settingCategories = computed(() =>
    [...new Set(this.settings().map((s) => s.category))].sort(),
  );

  protected readonly filteredSettings = computed(() => {
    const query = this.settingsQuery().trim().toLowerCase();
    const cat = this.selectedCategory();
    return this.settings().filter((s) => {
      if (cat !== 'all' && s.category !== cat) return false;
      if (!query) return true;
      return (
        s.key.toLowerCase().includes(query) ||
        s.category.toLowerCase().includes(query) ||
        (!s.isSecret && s.displayValue.toLowerCase().includes(query))
      );
    });
  });

  protected readonly filteredModels = computed(() => {
    const models = this.aiRuntime()?.models ?? [];
    const provider = this.selectedModelProvider();
    return provider === 'all' ? models : models.filter((m) => m.provider === provider);
  });

  protected readonly refundMessage = computed(() => {
    const inv = this.invoiceToRefund();
    return inv ? this.i18n.translate('editor.refund', { invoice: inv.invoiceNumber }) : '';
  });

  protected selectTab(tab: string): void {
    if (!VALID_TABS.has(tab)) return;
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParamsHandling: 'merge',
      queryParams: { tab },
    });
  }

  protected reloadActiveTab(): void {
    const tab = this.activeTab();
    if (tab === 'config') {
      this.healthResource.reload();
      this.settingsResource.reload();
      this.flagsResource.reload();
    } else if (tab === 'ai') {
      this.aiRuntimeResource.reload();
      this.aiAgentsResource.reload();
    } else {
      this.billingResource.reload();
    }
  }

  protected settingDraftValue(s: SystemSettingDto): string {
    return this.drafts().get(s.key)?.value ?? (s.isSecret ? '' : s.displayValue);
  }

  protected setDraftValue(setting: SystemSettingDto, value: string): void {
    this.drafts.update((rows) =>
      new Map(rows).set(setting.key, {
        value,
        version: rows.get(setting.key)?.version ?? setting.version,
      }),
    );
  }

  protected hasDraft(key: string): boolean {
    return this.drafts().has(key);
  }

  protected discard(key: string): void {
    this.drafts.update((rows) => {
      const next = new Map(rows);
      next.delete(key);
      return next;
    });
  }

  protected openSettingModal(setting: SystemSettingDto): void {
    this.editingSetting.set(setting);
  }

  protected closeSettingModal(): void {
    const current = this.editingSetting();
    if (current && this.pending.has(current.key)) return;
    if (current) this.discard(current.key);
    this.editingSetting.set(null);
  }

  protected async saveSettingModal(event: Event, setting: SystemSettingDto): Promise<void> {
    event.preventDefault();
    const draft = this.drafts().get(setting.key);
    if (!draft) return;
    if (draft.version !== setting.version || !acceptsSetting(setting, draft.value)) {
      this.feedbackTone.set('error');
      this.feedback.set(
        this.i18n.translate(
          draft.version !== setting.version ? 'editor.settingConflict' : 'editor.settingInvalid',
        ),
      );
      return;
    }
    if (!this.pending.start(setting.key)) return;
    this.feedback.set(null);
    try {
      const updated = await firstValueFrom(
        this.systemOperationsApi.updateSystemSetting(setting.key, draft.value, draft.version),
      );
      this.discard(setting.key);
      this.editingSetting.set(null);
      this.settingsResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(
        this.i18n.translate('notices.setting', { key: updated.key, version: updated.version }),
      );
    } catch (err: unknown) {
      if (normalizeHttpError(err).status === 409) {
        this.settingsResource.reload();
        this.feedbackTone.set('error');
        this.feedback.set(this.i18n.translate('editor.settingConflict'));
      } else {
        this.showError(err);
      }
    } finally {
      this.pending.finish(setting.key);
    }
  }

  protected async toggleFlag(flag: FeatureFlagDto, enabled: boolean): Promise<void> {
    if (!this.pending.start(flag.key)) return;
    this.feedback.set(null);
    try {
      const updated = await firstValueFrom(
        this.systemOperationsApi.updateFeatureFlag(flag.key, enabled, flag.version),
      );
      this.flagsResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(
        this.i18n.translate('notices.flag', { key: updated.key, version: updated.version }),
      );
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.pending.finish(flag.key);
    }
  }

  protected async toggleAiAgent(agent: AdminAiAgentSummaryDto): Promise<void> {
    const key = `agent:${agent.agentKey}`;
    if (!this.pending.start(key)) return;
    this.feedback.set(null);
    try {
      const next = !agent.isEnabled;
      await firstValueFrom(this.aiApi.toggleAgent(agent.agentKey, next));
      this.aiAgentsResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(
        `${agent.agentKey} · ${this.i18n.translate(next ? 'translations.enabled' : 'translations.disabled')}`,
      );
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.pending.finish(key);
    }
  }

  protected amount(cents: number, currency: string): string {
    return new Intl.NumberFormat(this.formatLocale(), { style: 'currency', currency }).format(
      cents / 100,
    );
  }

  protected readonly revenue = computed(() => {
    const data = this.overview();
    if (!data) return '—';
    const currencies = new Set(
      [...data.plans, ...data.recentInvoices].map((row) => row.currency.toUpperCase()),
    );
    const currency = currencies.size === 1 ? currencies.values().next().value : null;
    return currency ? this.amount(data.totalPaidRevenueCents, currency) : '—';
  });

  protected async confirmRefund(): Promise<void> {
    const inv = this.invoiceToRefund();
    if (!inv || this.refundingId()) return;
    this.refundingId.set(inv.id);
    this.feedback.set(null);
    try {
      const creditNote = await firstValueFrom(this.billingApi.adminRefundInvoice(inv.id));
      this.invoiceToRefund.set(null);
      this.feedbackTone.set('success');
      this.feedback.set(
        this.i18n.translate('notices.refund', {
          invoice: inv.invoiceNumber,
          note: creditNote.invoiceNumber,
        }),
      );
      this.billingResource.reload();
    } catch (err: unknown) {
      this.invoiceToRefund.set(null);
      this.showError(err);
    } finally {
      this.refundingId.set(null);
    }
  }

  private showError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedback.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
  }
}
