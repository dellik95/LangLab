import { rxResource } from '@angular/core/rxjs-interop';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { parseNumberInput } from '../../../shared/ui/input/number-input';
import { TranslationManagement } from './translation-management';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, effect, inject, linkedSignal, signal } from '@angular/core';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { KnowledgeApiService } from '../../../core/ai/knowledge-api.service';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiPageHeader,
  UiSelect,
  UiSelectOption,
  UiStatCard,
  UiTabItem,
  UiTabs,
  UiTextarea,
} from '../../../shared/ui';
import {
  AdminAgentEvalRunDto,
  AdminAgentVersionDto,
  AdminAiApiService,
  AdminAiSafetyReportDto,
  PlaygroundRunResultDto,
} from './admin-ai-api.service';

@Component({
  selector: 'll-admin-ai-page',
  imports: [
    TranslationManagement,
    DatePipe,
    DecimalPipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiInput,
    UiPageHeader,
    UiSelect,
    UiStatCard,
    UiTabs,
    UiTextarea,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'admin.aiOpsTitle' | t"
        [subtitle]="'admin.aiOpsSubtitle' | t"
      >
        <ll-icon headerIcon name="bot" [size]="22" />
        <ll-button headerActions variant="secondary" size="sm" (clicked)="reloadAll()">
          <ll-icon name="refresh" [size]="15" />
          {{ 'common.refresh' | t }}
        </ll-button>
      </ll-page-header>

      @if (feedbackMessage(); as msg) {
        <ll-alert [tone]="feedbackTone()" [message]="msg" />
      }

      <ll-tabs [ariaLabel]="'nav.adminAi' | t"
        [items]="tabs()"
        [(activeId)]="activeTab">

      @if (activeTab() === 'translations') {
        @defer (on immediate) {
          <ll-translation-management />
        } @loading {
          <p role="status">{{ 'common.loading' | t }}</p>
        } @error {
          <p role="alert">{{ 'common.errorGeneric' | t }}</p>
        }
      }

      <!-- TAB 1: AGENTS & VERSIONS (#97 [AG1]) -->
      @if (activeTab() === 'agents') {
        <div class="grid gap-5 lg:grid-cols-12">
          <!-- Agent List -->
          <div class="lg:col-span-5 space-y-3">
            @for (agent of agents(); track agent.agentKey) {
              <ll-card>
                <div
                  class="space-y-3 cursor-pointer"
                  role="button"
                  tabindex="0"
                  (click)="selectAgent(agent.agentKey)"
                  (keydown.enter)="selectAgent(agent.agentKey)"
                >
                  <div class="flex items-start justify-between gap-2">
                    <div class="flex items-center gap-2.5 min-w-0">
                      <span
                        class="inline-flex h-9 w-9 shrink-0 items-center justify-center rounded-xl"
                        [class]="
                          selectedAgentKey() === agent.agentKey
                            ? 'bg-[var(--color-primary)] text-white'
                            : 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]'
                        "
                      >
                        <ll-icon name="cpu" [size]="18" />
                      </span>
                      <div class="min-w-0">
                        <div class="font-bold text-sm text-[var(--color-text-primary)] truncate">
                          {{ agent.agentKey }}
                        </div>
                        <div class="text-xs text-[var(--color-text-secondary)] truncate">
                          {{ agent.provider }} · {{ agent.model }} · v{{ agent.activeVersion }}
                        </div>
                      </div>
                    </div>

                    <ll-badge [tone]="agent.isEnabled ? 'success' : 'neutral'" [dot]="true">
                      {{ (agent.isEnabled ? 'admin.aiEnabled' : 'admin.aiDisabled') | t }}
                    </ll-badge>
                  </div>

                  <div class="flex flex-wrap items-center justify-between gap-2 pt-2 border-t border-[var(--color-border)] text-xs">
                    <div class="flex items-center gap-2">
                      <ll-badge [tone]="evalTone(agent.evalStatus)">
                        Eval: {{ agent.evalStatus }}
                        @if (agent.evalPassRate !== null) {
                          ({{ agent.evalPassRate * 100 | number: '1.0-0' : formatLocale() }}%)
                        }
                      </ll-badge>
                      <span class="text-[var(--color-text-muted)]">
                        {{ agent.totalVersions }} {{ 'admin.aiVersionsShort' | t }}
                      </span>
                    </div>

                    <div class="flex items-center gap-1.5" (click)="$event.stopPropagation()">
                      <ll-button
                        size="sm"
                        [variant]="agent.isEnabled ? 'secondary' : 'primary'"
                        [disabled]="busy()"
                        (clicked)="toggleAgent(agent.agentKey, !agent.isEnabled)"
                      >
                        {{ (agent.isEnabled ? 'admin.aiDisable' : 'admin.aiEnable') | t }}
                      </ll-button>
                      @if (agent.hasRollbackTarget) {
                        <ll-button
                          size="sm"
                          variant="ghost"
                          [disabled]="busy()"
                          (clicked)="rollbackAgent(agent.agentKey, null)"
                        >
                          <ll-icon name="rotate-ccw" [size]="14" />
                          {{ 'admin.aiRollback' | t }}
                        </ll-button>
                      }
                    </div>
                  </div>
                </div>
              </ll-card>
            }
          </div>

          <!-- Selected Agent Version History -->
          <div class="lg:col-span-7 space-y-4">
            @if (agentDetail(); as detail) {
              <ll-card>
                <div class="space-y-4">
                  <div class="flex flex-wrap items-center justify-between gap-3">
                    <div>
                      <h2 class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                        <ll-icon name="layers" [size]="18" class="text-[var(--color-primary)]" />
                        {{ detail.agentKey }} — {{ 'admin.aiVersionHistory' | t }}
                      </h2>
                      <p class="text-xs text-[var(--color-text-secondary)]">
                        {{ 'admin.aiEvalGateHint' | t }}
                      </p>
                    </div>
                    <ll-button variant="primary" size="sm" (clicked)="openDraftEditorFromLatest()">
                      <ll-icon name="plus" [size]="15" />
                      {{ 'admin.aiNewDraftVersion' | t }}
                    </ll-button>
                  </div>

                  <div class="space-y-3">
                    @for (v of detail.versions; track v.id) {
                      <div
                        class="rounded-xl border p-3.5 space-y-2.5 transition-colors"
                        [class]="
                          v.isActive
                            ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)]/25'
                            : 'border-[var(--color-border)] bg-[var(--color-surface-canvas)]/40'
                        "
                      >
                        <div class="flex flex-wrap items-center justify-between gap-2">
                          <div class="flex flex-wrap items-center gap-2">
                            <span class="font-bold text-sm text-[var(--color-text-primary)]">
                              v{{ v.version }} · {{ v.promptVersion }}
                            </span>
                            <ll-badge [tone]="statusTone(v.status)" [dot]="true">
                              {{ v.status }}
                            </ll-badge>
                            <ll-badge [tone]="evalTone(v.evalStatus)">
                              Eval: {{ v.evalStatus }}
                              @if (v.evalPassRate !== null) {
                                ({{ v.evalPassRate * 100 | number: '1.0-0' : formatLocale() }}%)
                              }
                            </ll-badge>
                          </div>
                          <span class="text-xs text-[var(--color-text-muted)]">
                            {{ v.createdAtUtc | date: 'short' : undefined : formatLocale() }}
                          </span>
                        </div>

                        <div class="flex flex-wrap items-center gap-3 text-xs text-[var(--color-text-secondary)]">
                          <span>{{ v.provider }} / <strong>{{ v.model }}</strong></span>
                          <span>temp: {{ v.temperature }}</span>
                          <span>maxTokens: {{ v.maxOutputTokens }}</span>
                          <span>timeout: {{ v.timeoutSeconds }}s</span>
                        </div>

                        @if (v.notes) {
                          <p class="text-xs text-[var(--color-text-secondary)] italic">{{ v.notes }}</p>
                        }

                        <div class="flex flex-wrap items-center gap-2 pt-1">
                          <ll-button size="sm" variant="secondary" (clicked)="loadVersionInPlayground(v)">
                            <ll-icon name="code" [size]="14" />
                            {{ 'admin.aiOpenInPlayground' | t }}
                          </ll-button>
                          <ll-button
                            size="sm"
                            variant="secondary"
                            [loading]="evaluatingVersionId() === v.id"
                            [disabled]="busy()"
                            (clicked)="runGoldenEval(v)"
                          >
                            <ll-icon name="check-circle" [size]="14" />
                            {{ 'admin.aiRunGoldenEval' | t }}
                          </ll-button>
                          @if (!v.isActive && v.status === 'Draft') {
                            <ll-button
                              size="sm"
                              variant="primary"
                              [disabled]="busy() || v.evalStatus !== 'Passed'"
                              (clicked)="publishVersion(v)"
                            >
                              <ll-icon name="rocket" [size]="14" />
                              {{ 'admin.publish' | t }}
                            </ll-button>
                          }
                          @if (!v.isActive && v.status !== 'Draft') {
                            <ll-button
                              size="sm"
                              variant="ghost"
                              [disabled]="busy()"
                              (clicked)="rollbackAgent(v.agentKey, v.id)"
                            >
                              <ll-icon name="rotate-ccw" [size]="14" />
                              {{ 'admin.aiRestoreVersion' | t }}
                            </ll-button>
                          }
                        </div>
                      </div>
                    }
                  </div>
                </div>
              </ll-card>

              @if (latestEvalRun(); as evalRun) {
                <ll-card>
                  <div class="space-y-3">
                    <div class="flex flex-wrap items-center justify-between gap-2">
                      <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                        <ll-icon
                          [name]="evalRun.passed ? 'check-circle' : 'alert-triangle'"
                          [size]="16"
                          [class]="evalRun.passed ? 'text-[var(--color-success)]' : 'text-[var(--color-danger)]'"
                        />
                        {{ 'admin.aiLastEvalResult' | t }}: {{ evalRun.passedCases }}/{{ evalRun.totalCases }}
                        ({{ evalRun.passRate * 100 | number: '1.0-1' : formatLocale() }}% / min {{ evalRun.threshold * 100 | number: '1.0-0' : formatLocale() }}%)
                      </h3>
                      <ll-badge [tone]="evalRun.passed ? 'success' : 'danger'">
                        {{ evalRun.passed ? 'PASSED' : 'FAILED' }}
                      </ll-badge>
                    </div>
                    <div class="space-y-1.5">
                      @for (c of evalRun.cases; track c.caseId) {
                        <div class="flex items-start justify-between gap-2 rounded-lg border border-[var(--color-border)] px-3 py-2 text-xs">
                          <div class="min-w-0">
                            <span class="font-mono font-semibold">{{ c.caseId }}</span>
                            <span class="mx-1.5 text-[var(--color-text-muted)]">· {{ c.instructionLocale }} ·</span>
                            <span class="text-[var(--color-text-secondary)]">{{ c.inputPreview }}</span>
                            @if (c.failureReason) {
                              <p class="text-[var(--color-danger)] mt-0.5">{{ c.failureReason }}</p>
                            }
                          </div>
                          <ll-icon
                            [name]="c.passed ? 'check-circle' : 'x-circle'"
                            [size]="16"
                            [class]="c.passed ? 'text-[var(--color-success)]' : 'text-[var(--color-danger)]'"
                          />
                        </div>
                      }
                    </div>
                  </div>
                </ll-card>
              }
            }
          </div>
        </div>
      }

      <!-- TAB 2: PROMPTS & PLAYGROUND (#98 [AG2]) -->
      @if (activeTab() === 'playground') {
        <div class="grid gap-5 lg:grid-cols-12">
          <!-- Draft Editor -->
          <div class="lg:col-span-7 space-y-4">
            <ll-card>
              <div class="space-y-4">
                <div class="flex flex-wrap items-center justify-between gap-2">
                  <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                    <ll-icon name="sliders" [size]="18" class="text-[var(--color-primary)]" />
                    {{ 'admin.aiPromptEditorTitle' | t }}
                  </h2>
                  @if (editingDraftId(); as draftId) {
                    <ll-badge tone="primary">Draft ID: {{ draftId.slice(0, 8) }}</ll-badge>
                  } @else {
                    <ll-badge tone="neutral">{{ 'admin.aiNewDraftMode' | t }}</ll-badge>
                  }
                </div>

                <div class="grid gap-3 sm:grid-cols-3">
                  <ll-field [label]="'admin.aiAgent' | t" fieldId="pg-agent">
                    <ll-select
                      inputId="pg-agent"
                      [options]="agentSelectOptions()"
                      [value]="selectedAgentKey()"
                      (valueChange)="onPlaygroundAgentSelect($event)"
                    />
                  </ll-field>

                  <ll-field [label]="'admin.aiModel' | t" fieldId="pg-model">
                    <ll-select
                      inputId="pg-model"
                      [options]="modelSelectOptions"
                      [(value)]="draftModel"
                    />
                  </ll-field>

                  <ll-field [label]="'admin.aiPromptVersion' | t" fieldId="pg-prompt-version">
                    <ll-input inputId="pg-prompt-version" [(value)]="draftPromptVersion" placeholder="translator-v3" />
                  </ll-field>
                </div>

                <div class="grid gap-3 sm:grid-cols-3">
                  <ll-field [label]="'admin.aiTemperature' | t" fieldId="pg-temp"
                    [errorMessage]="agentDetail() && temperature() === null
                      ? ('common.numberRange' | t: { min: agentDetail()!.minTemperature, max: agentDetail()!.maxTemperature }) : null">
                    <ll-input inputId="pg-temp" type="number" step="any" [min]="agentDetail()?.minTemperature" [max]="agentDetail()?.maxTemperature" [(value)]="draftTemperature" />
                  </ll-field>
                  <ll-field [label]="'admin.aiMaxTokens' | t" fieldId="pg-max-tokens"
                    [errorMessage]="agentDetail() && outputTokens() === null
                      ? ('common.integerRange' | t: { min: agentDetail()!.minOutputTokens, max: agentDetail()!.maxOutputTokens }) : null">
                    <ll-input inputId="pg-max-tokens" type="number" [min]="agentDetail()?.minOutputTokens" [max]="agentDetail()?.maxOutputTokens" [(value)]="draftMaxTokens" />
                  </ll-field>
                  <ll-field [label]="'admin.aiNotes' | t" fieldId="pg-notes">
                    <ll-input inputId="pg-notes" [(value)]="draftNotes" [placeholder]="'admin.aiNotesPlaceholder' | t" />
                  </ll-field>
                </div>

                <ll-field
                  [label]="'admin.aiSystemPromptTemplate' | t"
                  fieldId="pg-template"
                  [hint]="'admin.aiPlaceholdersHint' | t"
                >
                  <ll-textarea inputId="pg-template" [rows]="10" [monospace]="true" [(value)]="draftTemplate" />
                </ll-field>

                <ll-field [label]="'admin.aiLanguageOverridesJson' | t" fieldId="pg-overrides">
                  <ll-textarea
                    inputId="pg-overrides"
                    [rows]="3"
                    [monospace]="true"
                    [(value)]="draftLanguageOverrides"
                    placeholder='{"es": "Note ser vs estar clearly."}'
                  />
                </ll-field>

                <div class="flex flex-wrap items-center justify-between gap-2 pt-2 border-t border-[var(--color-border)]">
                  <div class="flex flex-wrap items-center gap-2">
                    <ll-button variant="primary" [loading]="busy()" [disabled]="!generationSettings()" (clicked)="saveDraftVersion()">
                      <ll-icon name="check" [size]="15" />
                      {{ (editingDraftId() ? 'admin.aiUpdateDraft' : 'admin.aiSaveNewDraft') | t }}
                    </ll-button>
                    @if (editingDraftVersion(); as dv) {
                      <ll-button
                        variant="secondary"
                        [loading]="evaluatingVersionId() === dv.id"
                        [disabled]="busy()"
                        (clicked)="runGoldenEval(dv)"
                      >
                        <ll-icon name="check-circle" [size]="15" />
                        {{ 'admin.aiRunGoldenEval' | t }}
                      </ll-button>
                      <ll-button
                        variant="primary"
                        [disabled]="busy() || dv.evalStatus !== 'Passed'"
                        (clicked)="publishVersion(dv)"
                      >
                        <ll-icon name="rocket" [size]="15" />
                        {{ 'admin.publish' | t }}
                      </ll-button>
                    }
                  </div>
                  @if (editingDraftVersion(); as dv) {
                    <ll-badge [tone]="evalTone(dv.evalStatus)">
                      Gate: {{ dv.evalStatus }}
                    </ll-badge>
                  }
                </div>
              </div>
            </ll-card>
          </div>

          <!-- Interactive Playground Runner -->
          <div class="lg:col-span-5 space-y-4">
            <ll-card>
              <div class="space-y-4">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="terminal" [size]="18" class="text-[var(--color-primary)]" />
                  {{ 'admin.aiPlaygroundTitle' | t }}
                </h2>

                <div class="grid gap-3 sm:grid-cols-3 items-end">
                  <ll-field [label]="'admin.courseTargetLanguage' | t" fieldId="pg-lang">
                    <ll-select inputId="pg-lang" [options]="languageOptions()" [(value)]="pgTargetLanguage" />
                  </ll-field>
                  <ll-field [label]="'admin.courseInstructionLocale' | t" fieldId="pg-locale">
                    <ll-select inputId="pg-locale" [options]="localeOptions()" [(value)]="pgInstructionLocale" />
                  </ll-field>
                  <ll-field [label]="'admin.courseLevel' | t" fieldId="pg-level">
                    <ll-select inputId="pg-level" [options]="levelOptions()" [(value)]="pgLevelCode" />
                  </ll-field>
                </div>

                <ll-field [label]="'admin.aiSampleInput' | t" fieldId="pg-sample">
                  <ll-textarea
                    inputId="pg-sample"
                    [rows]="3"
                    [(value)]="pgSampleInput"
                    [placeholder]="'admin.aiSampleInputPlaceholder' | t"
                  />
                </ll-field>

                <ll-button variant="primary" [loading]="runningPlayground()" [disabled]="!generationSettings()" (clicked)="executePlayground()">
                  <ll-icon name="play" [size]="15" />
                  {{ 'admin.aiRunPlayground' | t }}
                </ll-button>

                @if (playgroundResult(); as res) {
                  <div class="space-y-3 pt-3 border-t border-[var(--color-border)]">
                    <div class="flex flex-wrap items-center gap-2 text-xs">
                      <ll-badge tone="primary">{{ res.model }}</ll-badge>
                      <ll-badge tone="neutral">{{ res.inputTokens + res.outputTokens }} tok</ll-badge>
                      <ll-badge tone="neutral">{{ res.durationMs }} ms</ll-badge>
                      <ll-badge tone="neutral">€{{ res.costEur | number: '1.4-6' : formatLocale() }} / \${{ res.costUsd | number: '1.4-6' : formatLocale() }}</ll-badge>
                      <ll-badge [tone]="res.inputModerationAllowed && res.outputModerationAllowed ? 'success' : 'danger'">
                        {{ res.inputModerationAllowed && res.outputModerationAllowed ? 'Safety OK' : 'Moderated' }}
                      </ll-badge>
                    </div>

                    <div class="text-xs font-mono text-[var(--color-text-muted)]">
                      traceId: {{ res.traceId }} · override: {{ res.languageOverrideKey }}
                    </div>

                    <div class="space-y-1">
                      <div class="text-xs font-bold uppercase text-[var(--color-text-secondary)]">
                        {{ 'admin.aiPlaygroundOutput' | t }}
                      </div>
                      <pre class="max-h-60 overflow-auto rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3 text-xs font-mono whitespace-pre-wrap">{{ res.rawOutput }}</pre>
                    </div>

                    <details class="rounded-xl border border-[var(--color-border)] p-2.5 text-xs">
                      <summary class="cursor-pointer font-semibold text-[var(--color-text-secondary)]">
                        {{ 'admin.aiRenderedSystemPrompt' | t }}
                      </summary>
                      <pre class="mt-2 max-h-48 overflow-auto whitespace-pre-wrap font-mono text-[11px] text-[var(--color-text-secondary)]">{{ res.renderedSystemPrompt }}</pre>
                    </details>
                  </div>
                }
              </div>
            </ll-card>
          </div>
        </div>
      }

      <!-- TAB 3: LOGS & COSTS (#99 [AG3]) -->
      @if (activeTab() === 'logs') {
        <div class="space-y-5">
          <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <ll-select [options]="periodOptions()" [(value)]="logsPeriod" icon="clock" />
            <ll-select [options]="agentFilterOptions()" [(value)]="logsAgentFilter" icon="cpu" />
            <ll-select [options]="languageFilterOptions()" [(value)]="logsLangFilter" icon="globe" />
            <ll-input
              type="search"
              icon="search"
              [clearable]="true"
              [(value)]="logsTraceSearch"
              [placeholder]="'admin.aiSearchTracePlaceholder' | t"
            />
          </div>

          @if (usageSummary(); as usage) {
            <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <ll-stat-card [value]="usage.totalRequests" [label]="'admin.aiKpiRequests' | t" tone="primary">
                <ll-icon statIcon name="activity" [size]="20" />
              </ll-stat-card>
              <ll-stat-card
                [value]="usage.totalInputTokens + usage.totalOutputTokens"
                [label]="'admin.aiKpiTokens' | t"
                tone="sky"
              >
                <ll-icon statIcon name="bolt" [size]="20" />
              </ll-stat-card>
              <ll-stat-card
                [value]="'€' + (usage.totalCostEur | number: '1.2-4' : formatLocale())"
                [label]="'admin.aiKpiCost' | t"
                tone="success"
              >
                <ll-icon statIcon name="credit-card" [size]="20" />
              </ll-stat-card>
              <ll-stat-card
                [value]="usage.p95DurationMs + ' ms'"
                [label]="'admin.aiKpiP95Latency' | t"
                [tone]="usage.errorRatePercent > 5 ? 'warm' : 'primary'"
              >
                <ll-icon statIcon name="clock" [size]="20" />
              </ll-stat-card>
            </div>

            <div class="grid gap-4 lg:grid-cols-2">
              <ll-card>
                <div class="space-y-3">
                  <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                    <ll-icon name="bar-chart" [size]="16" class="text-[var(--color-primary)]" />
                    {{ 'admin.aiBreakdownByAgent' | t }}
                  </h3>
                  <div class="overflow-x-auto">
                    <table class="w-full text-xs">
                      <caption class="sr-only">{{ 'admin.aiBreakdownByAgent' | t }}</caption>
                      <thead>
                        <tr class="border-b border-[var(--color-border)] text-left text-[var(--color-text-secondary)]">
                          <th scope="col" class="py-2 pr-3">{{ 'admin.aiAgent' | t }}</th>
                          <th scope="col" class="py-2 pr-3 text-right">{{ 'admin.aiKpiRequests' | t }}</th>
                          <th scope="col" class="py-2 pr-3 text-right">{{ 'admin.aiErrors' | t }}</th>
                          <th scope="col" class="py-2 pr-3 text-right">EUR</th>
                          <th scope="col" class="py-2 text-right">{{ 'controls.avg' | t }}</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (row of usage.byAgent; track row.key) {
                          <tr class="border-b border-[var(--color-border)]/50">
                            <td class="py-2 pr-3 font-semibold">{{ row.key }}</td>
                            <td class="py-2 pr-3 text-right">{{ row.requests }}</td>
                            <td class="py-2 pr-3 text-right">{{ row.errors }}</td>
                            <td class="py-2 pr-3 text-right font-mono">€{{ row.costEur | number: '1.4-6' : formatLocale() }}</td>
                            <td class="py-2 text-right font-mono">{{ row.avgDurationMs }}</td>
                          </tr>
                        } @empty {
                          <tr>
                            <td colspan="5" class="py-4 text-center text-[var(--color-text-muted)]">
                              {{ 'common.noResults' | t }}
                            </td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                </div>
              </ll-card>

              <ll-card>
                <div class="space-y-3">
                  <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                    <ll-icon name="globe" [size]="16" class="text-[var(--color-primary)]" />
                    {{ 'admin.aiBreakdownByLanguage' | t }}
                  </h3>
                  <div class="overflow-x-auto">
                    <table class="w-full text-xs">
                      <caption class="sr-only">{{ 'admin.aiBreakdownByLanguage' | t }}</caption>
                      <thead>
                        <tr class="border-b border-[var(--color-border)] text-left text-[var(--color-text-secondary)]">
                          <th scope="col" class="py-2 pr-3">{{ 'admin.courseTargetLanguage' | t }}</th>
                          <th scope="col" class="py-2 pr-3 text-right">{{ 'admin.aiKpiRequests' | t }}</th>
                          <th scope="col" class="py-2 pr-3 text-right">{{ 'admin.aiKpiTokens' | t }}</th>
                          <th scope="col" class="py-2 text-right">USD / EUR</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (row of usage.byLanguage; track row.key) {
                          <tr class="border-b border-[var(--color-border)]/50">
                            <td class="py-2 pr-3 uppercase font-bold">{{ row.key }}</td>
                            <td class="py-2 pr-3 text-right">{{ row.requests }}</td>
                            <td class="py-2 pr-3 text-right">{{ row.inputTokens + row.outputTokens }}</td>
                            <td class="py-2 text-right font-mono">\${{ row.costUsd | number: '1.4-6' : formatLocale() }} / €{{ row.costEur | number: '1.4-6' : formatLocale() }}</td>
                          </tr>
                        } @empty {
                          <tr>
                            <td colspan="4" class="py-4 text-center text-[var(--color-text-muted)]">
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

          <ll-card>
            <div class="space-y-3">
              <div class="flex flex-wrap items-center justify-between gap-2">
                <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="file-text" [size]="16" class="text-[var(--color-primary)]" />
                  {{ 'admin.aiExecutionLogsTitle' | t }}
                </h3>
                <span class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'admin.aiNoPiiNotice' | t }}
                </span>
              </div>

              <div class="overflow-x-auto">
                <table class="w-full text-xs">
                  <caption class="sr-only">{{ 'admin.aiExecutionLogsTitle' | t }}</caption>
                  <thead>
                    <tr class="border-b border-[var(--color-border)] text-left text-[var(--color-text-secondary)]">
                      <th scope="col" class="py-2 pr-3">{{ 'controls.trace' | t }}</th>
                      <th scope="col" class="py-2 pr-3">{{ 'admin.aiAgent' | t }}</th>
                      <th scope="col" class="py-2 pr-3">{{ 'admin.aiModel' | t }}</th>
                      <th scope="col" class="py-2 pr-3">{{ 'controls.lang' | t }}</th>
                      <th scope="col" class="py-2 pr-3 text-right">{{ 'controls.tokens' | t }}</th>
                      <th scope="col" class="py-2 pr-3 text-right">ms</th>
                      <th scope="col" class="py-2 pr-3">{{ 'common.status' | t }}</th>
                      <th scope="col" class="py-2 text-right">{{ 'admin.aiTime' | t }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (log of logsPage()?.items ?? []; track log.id) {
                      <tr class="border-b border-[var(--color-border)]/50">
                        <td class="py-2 pr-3 font-mono text-[11px]">{{ log.traceId }}</td>
                        <td class="py-2 pr-3 font-semibold">{{ log.agentKey }}</td>
                        <td class="py-2 pr-3">{{ log.model }}</td>
                        <td class="py-2 pr-3 uppercase">{{ log.targetLanguage }} / {{ log.levelCode }}</td>
                        <td class="py-2 pr-3 text-right font-mono">{{ log.inputTokens + log.outputTokens }}</td>
                        <td class="py-2 pr-3 text-right font-mono">{{ log.durationMs }}</td>
                        <td class="py-2 pr-3">
                          <ll-badge [tone]="log.status === 'Succeeded' ? 'success' : 'danger'">
                            {{ log.status }}
                          </ll-badge>
                        </td>
                        <td class="py-2 text-right text-[var(--color-text-muted)]">
                          {{ log.createdAtUtc | date: 'short' : undefined : formatLocale() }}
                        </td>
                      </tr>
                    } @empty {
                      <tr>
                        <td colspan="8" class="py-6 text-center text-[var(--color-text-muted)]">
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

      <!-- TAB 4: SAFETY REPORTS (#99 [AG3]) -->
      @if (activeTab() === 'reports') {
        <div class="space-y-4">
          <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            <ll-select [options]="reportStatusFilterOptions()" [(value)]="reportsStatusFilter" icon="filter" />
            <ll-select [options]="agentFilterOptions()" [(value)]="reportsAgentFilter" icon="cpu" />
          </div>

          <ll-card>
            <div class="space-y-3">
              <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="shield" [size]="16" class="text-[var(--color-primary)]" />
                {{ 'admin.aiSafetyReportsTitle' | t }}
              </h3>

              <div class="space-y-3">
                @for (rep of reportsPage()?.items ?? []; track rep.id) {
                  <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2.5">
                    <div class="flex flex-wrap items-center justify-between gap-2">
                      <div class="flex items-center gap-2 text-xs">
                        <ll-badge tone="primary">{{ rep.agentKey }}</ll-badge>
                        <span class="font-mono text-[var(--color-text-muted)]">{{ rep.traceId }}</span>
                        <span class="font-mono text-[var(--color-text-muted)]">{{ rep.anonymizedUserHash }}</span>
                      </div>
                      <ll-badge [tone]="reportTone(rep.status)" [dot]="true">{{ rep.status }}</ll-badge>
                    </div>
                    <p class="text-sm font-medium text-[var(--color-text-primary)]">{{ rep.reason }}</p>
                    @if (rep.snippet) {
                      <p class="rounded-lg bg-[var(--color-surface-canvas)] px-3 py-2 text-xs text-[var(--color-text-secondary)]">
                        {{ rep.snippet }}
                      </p>
                    }
                    <div class="flex flex-wrap items-center justify-between gap-2 pt-2 border-t border-[var(--color-border)]">
                      <span class="text-xs text-[var(--color-text-muted)]">
                        {{ rep.createdAtUtc | date: 'short' : undefined : formatLocale() }}
                      </span>
                      <div class="flex items-center gap-1.5">
                        <ll-button size="sm" variant="secondary" [disabled]="busy()" (clicked)="setReportStatus(rep, 'Reviewed')">
                          {{ 'controls.reviewed' | t }}
                        </ll-button>
                        <ll-button size="sm" variant="primary" [disabled]="busy()" (clicked)="setReportStatus(rep, 'Resolved')">
                          {{ 'controls.resolved' | t }}
                        </ll-button>
                        <ll-button size="sm" variant="ghost" [disabled]="busy()" (clicked)="setReportStatus(rep, 'Dismissed')">
                          {{ 'controls.dismissed' | t }}
                        </ll-button>
                      </div>
                    </div>
                  </div>
                } @empty {
                  <div class="py-8 text-center text-sm text-[var(--color-text-muted)]">
                    {{ 'common.noResults' | t }}
                  </div>
                }
              </div>
            </div>
          </ll-card>
        </div>
      }
      <!-- TAB 5: RAG KNOWLEDGE INDEX (#56 [X07]) -->
      @if (activeTab() === 'knowledge') {
        <div class="space-y-4">
          @if (knowledgeStats(); as ks) {
            <div class="grid gap-4 sm:grid-cols-3">
              <ll-stat-card [value]="ks.totalActiveChunks" [label]="'m4.ragActiveChunksKpi' | t" tone="primary">
                <ll-icon statIcon name="layers" [size]="20" />
              </ll-stat-card>
              <ll-stat-card [value]="ks.distinctLessons" [label]="'m4.ragIndexedLessonsKpi' | t" tone="success">
                <ll-icon statIcon name="book-open" [size]="20" />
              </ll-stat-card>
              <ll-stat-card [value]="ks.totalInactiveChunks" [label]="'m4.ragArchivedChunksKpi' | t" tone="warm">
                <ll-icon statIcon name="folder" [size]="20" />
              </ll-stat-card>
            </div>
          }

          <ll-card>
            <div class="flex flex-wrap items-center justify-between gap-4">
              <div class="space-y-1">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="sparkles" [size]="18" class="text-[var(--color-primary)]" />
                  {{ 'm4.ragAdminTitle' | t }}
                </h2>
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'm4.ragAdminSubtitle' | t }}
                </p>
              </div>
              <ll-button variant="primary" [loading]="busy()" (clicked)="reindexKnowledge()">
                <ll-icon name="refresh" [size]="15" />
                {{ 'm4.ragReindexBtn' | t }}
              </ll-button>
            </div>
          </ll-card>
        </div>
      }
      </ll-tabs>
    </section>
  `,
})
export class AdminAiPage {
  private readonly api = inject(AdminAiApiService);
  private readonly languages = inject(LanguageRegistryStore);
  private readonly knowledgeApi = inject(KnowledgeApiService);

  protected readonly activeTab = signal<string>('agents');
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly selectedAgentKey = linkedSignal({
    source: () => this.agents(),
    computation: (agents, previous): string =>
      agents.find(agent => agent.agentKey === previous?.value)?.agentKey ?? agents[0]?.agentKey ?? '',
  });
  protected readonly busy = signal(false);
  protected readonly runningPlayground = signal(false);
  protected readonly evaluatingVersionId = signal<string | null>(null);
  protected readonly feedbackMessage = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  // Draft editor state
  protected readonly editingDraftId = signal<string | null>(null);
  protected readonly draftModel = signal('gpt-4.1-nano');
  protected readonly draftPromptVersion = signal('');
  protected readonly draftTemperature = signal('');
  protected readonly draftMaxTokens = signal('');
  protected readonly draftNotes = signal('');
  protected readonly draftTemplate = signal('');
  protected readonly draftLanguageOverrides = signal('{}');

  // Playground state
  protected readonly pgTargetLanguage = this.languages.languageSelection();
  protected readonly pgInstructionLocale = signal<string>(this.i18n.locale());
  protected readonly levelOptions = this.languages.levelOptions;
  protected readonly pgLevelCode = this.languages.levelSelection();
  protected readonly pgSampleInput = signal('Привіт, як справи?');
  protected readonly playgroundResult = signal<PlaygroundRunResultDto | null>(null);
  protected readonly latestEvalRun = signal<AdminAgentEvalRunDto | null>(null);

  // Logs & Reports filters
  protected readonly logsPeriod = signal<string>('30d');
  protected readonly logsAgentFilter = signal<string>('all');
  protected readonly logsLangFilter = signal<string>('all');
  protected readonly logsTraceSearch = signal<string>('');
  protected readonly reportsStatusFilter = signal<string>('all');
  protected readonly reportsAgentFilter = signal<string>('all');

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'translations', label: this.i18n.translate('controls.translations'), iconName: 'book-open' },
    { id: 'agents', label: this.i18n.translate('controls.agents'), iconName: 'cpu' },
    { id: 'playground', label: this.i18n.translate('controls.prompts'), iconName: 'sliders' },
    { id: 'knowledge', label: this.i18n.translate('controls.knowledge'), iconName: 'book-open' },
    { id: 'logs', label: this.i18n.translate('controls.logs'), iconName: 'bar-chart' },
    { id: 'reports', label: this.i18n.translate('controls.reports'), iconName: 'shield' },
  ]);

  protected readonly modelSelectOptions: readonly UiSelectOption[] = [
    { value: 'gpt-4.1-nano', label: 'gpt-4.1-nano', badge: 'Fast' },
    { value: 'gpt-4.1-mini', label: 'gpt-4.1-mini', badge: 'Balanced' },
    { value: 'gpt-4.1', label: 'gpt-4.1', badge: 'Quality' },
  ];

  protected readonly localeOptions = computed(() => this.languages.instructionLocales().map(value => ({
    value, label: new Intl.DisplayNames([value], { type: 'language' }).of(value) ?? value,
  })));

  protected readonly periodOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '7d', label: this.i18n.translate('controls.days', { count: 7 }) },
    { value: '30d', label: this.i18n.translate('controls.days', { count: 30 }) },
    { value: '90d', label: this.i18n.translate('controls.days', { count: 90 }) },
  ]);

  protected readonly reportStatusFilterOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('controls.allStatus') },
    { value: 'Open', label: 'Open' },
    { value: 'Reviewed', label: 'Reviewed' },
    { value: 'Resolved', label: 'Resolved' },
    { value: 'Dismissed', label: 'Dismissed' },
  ]);

  private readonly agentsResource = rxResource({
    stream: () => this.api.listAgents(),
  });

  private readonly knowledgeStatsResource = rxResource({
    params: () => this.activeTab() === 'knowledge' ? true : undefined,
    stream: () => this.knowledgeApi.getKnowledgeStats(),
  });

  protected readonly knowledgeStats = computed(() => this.knowledgeStatsResource.hasValue() ? this.knowledgeStatsResource.value() : null);

  protected async reindexKnowledge(): Promise<void> {
    this.busy.set(true);
    this.feedbackMessage.set(null);
    try {
      const res = await firstValueFrom(this.knowledgeApi.reindexKnowledge());
      this.knowledgeStatsResource.reload();
      this.feedbackTone.set('success');
      this.feedbackMessage.set(
        this.i18n.translate('notices.indexed', { lessons: res.indexedLessons, chunks: res.indexedChunks, archived: res.archivedLessons }),
      );
    } catch {
      this.feedbackTone.set('error');
      this.feedbackMessage.set(this.i18n.translate('notices.indexFailed'));
    } finally {
      this.busy.set(false);
    }
  }

  private readonly agentDetailResource = rxResource({
    params: () => this.activeTab() === 'agents' || this.activeTab() === 'playground'
      ? this.selectedAgentKey() || undefined : undefined,
    stream: ({ params }) => this.api.getAgentDetail(params),
  });

  private readonly usageResource = rxResource({
    params: () => this.activeTab() === 'logs' ? ({
      period: this.logsPeriod() as '7d' | '30d' | '90d',
      agentKey: this.logsAgentFilter(),
      targetLanguage: this.logsLangFilter(),
    }) : undefined,
    stream: ({ params }) => this.api.getUsageSummary(params.period, params.agentKey, params.targetLanguage),
  });

  private readonly logsResource = rxResource({
    params: () => this.activeTab() === 'logs' ? ({
      period: this.logsPeriod(),
      agentKey: this.logsAgentFilter(),
      targetLanguage: this.logsLangFilter(),
      traceId: this.logsTraceSearch(),
    }) : undefined,
    stream: ({ params }) => this.api.queryLogs(params),
  });

  private readonly reportsResource = rxResource({
    params: () => this.activeTab() === 'reports' ? ({
      status: this.reportsStatusFilter(),
      agentKey: this.reportsAgentFilter(),
    }) : undefined,
    stream: ({ params }) => this.api.querySafetyReports(params),
  });

  protected readonly agents = computed(() => this.agentsResource.hasValue() ? this.agentsResource.value() : []);
  protected readonly agentDetail = computed(() => this.agentDetailResource.hasValue() ? this.agentDetailResource.value() : null);
  protected readonly usageSummary = computed(() => this.usageResource.hasValue() ? this.usageResource.value() : null);
  protected readonly logsPage = computed(() => this.logsResource.hasValue() ? this.logsResource.value() : null);
  protected readonly reportsPage = computed(() => this.reportsResource.hasValue() ? this.reportsResource.value() : null);

  protected readonly editingDraftVersion = computed(() => {
    const id = this.editingDraftId();
    if (!id) return null;
    return this.agentDetail()?.versions.find((v) => v.id === id) ?? null;
  });

  protected readonly agentSelectOptions = computed<readonly UiSelectOption[]>(() =>
    this.agents().map((a) => ({
      value: a.agentKey,
      label: a.agentKey,
      badge: `v${a.activeVersion}`,
    })),
  );

  protected readonly agentFilterOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('notices.agents') },
    ...this.agents().map((a) => ({ value: a.agentKey, label: a.agentKey })),
  ]);

  protected readonly languageOptions = this.languages.languageOptions;

  protected readonly languageFilterOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('controls.allLanguages') },
    ...this.languageOptions(),
  ]);

  protected readonly temperature = computed(() => {
    const limits = this.agentDetail();
    return limits && parseNumberInput(this.draftTemperature(), { min: limits.minTemperature, max: limits.maxTemperature });
  });
  protected readonly outputTokens = computed(() => {
    const limits = this.agentDetail();
    return limits && parseNumberInput(this.draftMaxTokens(), {
      min: limits.minOutputTokens, max: limits.maxOutputTokens, integer: true,
    });
  });
  protected readonly generationSettings = computed(() => {
    const temperature = this.temperature();
    const maxOutputTokens = this.outputTokens();
    return temperature === null || maxOutputTokens === null ? null : { temperature, maxOutputTokens };
  });

  private lastPopulatedAgentKey: string | null = null;

  constructor() {
    effect(() => {
      const detail = this.agentDetail();
      if (detail && detail.agentKey !== this.lastPopulatedAgentKey) {
        this.lastPopulatedAgentKey = detail.agentKey;
        const active = detail.versions.find((v) => v.isActive) ?? detail.versions[0];
        if (active) {
          this.populateDraftFields(active, active.status === 'Draft' ? active.id : null);
        } else {
          this.draftTemperature.set(String(detail.defaultTemperature));
          this.draftMaxTokens.set(String(detail.defaultOutputTokens));
        }
      }
    });
  }

  protected onTabChange(tabId: string): void {
    this.activeTab.set(tabId);
  }

  protected selectAgent(agentKey: string): void {
    this.lastPopulatedAgentKey = null;
    this.selectedAgentKey.set(agentKey);
    this.latestEvalRun.set(null);
    this.draftTemplate.set('');
    this.editingDraftId.set(null);
  }

  protected onPlaygroundAgentSelect(agentKey: string): void {
    this.selectAgent(agentKey);
  }

  protected openDraftEditorFromLatest(): void {
    const detail = this.agentDetail();
    const base = detail?.versions.find((v) => v.isActive) ?? detail?.versions[0];
    if (base) {
      this.populateDraftFields(base, null);
      this.draftPromptVersion.set(`${base.agentKey}-v${base.version + 1}`);
      this.draftNotes.set('');
    }
    this.activeTab.set('playground');
  }

  protected loadVersionInPlayground(v: AdminAgentVersionDto): void {
    this.populateDraftFields(v, v.status === 'Draft' ? v.id : null);
    this.activeTab.set('playground');
  }

  private populateDraftFields(v: AdminAgentVersionDto, draftId: string | null): void {
    this.editingDraftId.set(draftId);
    this.draftModel.set(v.model);
    this.draftPromptVersion.set(v.promptVersion);
    this.draftTemperature.set(String(v.temperature));
    this.draftMaxTokens.set(String(v.maxOutputTokens));
    this.draftNotes.set(v.notes ?? '');
    this.draftTemplate.set(v.systemPromptTemplate);
    this.draftLanguageOverrides.set(v.languageOverridesJson || '{}');
  }

  protected async saveDraftVersion(): Promise<void> {
    const settings = this.generationSettings();
    if (!settings) return;
    this.busy.set(true);
    this.feedbackMessage.set(null);
    try {
      const agentKey = this.selectedAgentKey();
      const payload = {
        provider: 'AzureOpenAI',
        model: this.draftModel(),
        promptVersion: this.draftPromptVersion() || `${agentKey}-draft`,
        schemaVersion: '1.0',
        systemPromptTemplate: this.draftTemplate(),
        enabledToolsJson: '[]',
        languageOverridesJson: this.draftLanguageOverrides() || '{}',
        ...settings,
        timeoutSeconds: 30,
        inputPricePer1kTokensUsd: 0.0001,
        outputPricePer1kTokensUsd: 0.0004,
        notes: this.draftNotes() || null,
      };

      const draftId = this.editingDraftId();
      const saved = draftId
        ? await firstValueFrom(this.api.updateDraftVersion(agentKey, draftId, payload))
        : await firstValueFrom(this.api.createVersion(agentKey, payload));

      this.editingDraftId.set(saved.id);
      this.feedbackTone.set('success');
      this.feedbackMessage.set(this.i18n.translate('notices.draft', { version: saved.version, prompt: saved.promptVersion }));
      this.reloadAgentResources();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async executePlayground(): Promise<void> {
    const settings = this.generationSettings();
    if (!settings) return;
    this.runningPlayground.set(true);
    this.feedbackMessage.set(null);
    try {
      const res = await firstValueFrom(
        this.api.runPlayground({
          agentKey: this.selectedAgentKey(),
          versionId: this.editingDraftId(),
          systemPromptTemplate: this.draftTemplate() || null,
          languageOverridesJson: this.draftLanguageOverrides() || null,
          model: this.draftModel(),
          ...settings,
          targetLanguage: this.pgTargetLanguage(),
          targetVariant: null,
          instructionLocale: this.pgInstructionLocale(),
          levelCode: this.pgLevelCode(),
          sampleInput: this.pgSampleInput(),
        }),
      );
      this.playgroundResult.set(res);
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.runningPlayground.set(false);
    }
  }

  protected async runGoldenEval(v: AdminAgentVersionDto): Promise<void> {
    this.evaluatingVersionId.set(v.id);
    this.feedbackMessage.set(null);
    try {
      const result = await firstValueFrom(this.api.evaluateVersion(v.agentKey, v.id, this.pgTargetLanguage()));
      this.latestEvalRun.set(result);
      this.feedbackTone.set(result.passed ? 'success' : 'error');
      this.feedbackMessage.set(
        result.passed
          ? this.i18n.translate('notices.passed', { passed: result.passedCases, total: result.totalCases, rate: Math.round(result.passRate * 100), version: v.version })
          : this.i18n.translate('notices.failed', { passed: result.passedCases, total: result.totalCases }),
      );
      this.reloadAgentResources();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.evaluatingVersionId.set(null);
    }
  }

  protected async publishVersion(v: AdminAgentVersionDto): Promise<void> {
    this.busy.set(true);
    this.feedbackMessage.set(null);
    try {
      const published = await firstValueFrom(this.api.publishVersion(v.agentKey, v.id));
      this.editingDraftId.set(null);
      this.feedbackTone.set('success');
      this.feedbackMessage.set(this.i18n.translate('notices.published', { version: published.version, prompt: published.promptVersion, agent: published.agentKey }));
      this.reloadAgentResources();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async rollbackAgent(agentKey: string, targetVersionId: string | null): Promise<void> {
    this.busy.set(true);
    this.feedbackMessage.set(null);
    try {
      const restored = await firstValueFrom(this.api.rollbackAgent(agentKey, targetVersionId));
      this.feedbackTone.set('success');
      this.feedbackMessage.set(this.i18n.translate('notices.rollback', { agent: agentKey, version: restored.version, prompt: restored.promptVersion }));
      this.reloadAgentResources();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async toggleAgent(agentKey: string, isEnabled: boolean): Promise<void> {
    this.busy.set(true);
    this.feedbackMessage.set(null);
    try {
      await firstValueFrom(this.api.toggleAgent(agentKey, isEnabled));
      this.feedbackTone.set('success');
      this.feedbackMessage.set(`${agentKey}: ${this.i18n.translate(isEnabled ? 'translations.enabled' : 'translations.disabled')}.`);
      this.reloadAgentResources();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async setReportStatus(rep: AdminAiSafetyReportDto, status: string): Promise<void> {
    this.busy.set(true);
    try {
      await firstValueFrom(this.api.updateSafetyReportStatus(rep.id, status, null));
      this.reportsResource.reload();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected reloadAll(): void {
    this.reloadAgentResources();
    this.usageResource.reload();
    this.logsResource.reload();
    this.reportsResource.reload();
  }

  private reloadAgentResources(): void {
    this.agentsResource.reload();
    this.agentDetailResource.reload();
  }

  protected statusTone(status: string): 'success' | 'primary' | 'neutral' {
    if (status === 'Published') return 'success';
    if (status === 'Draft') return 'primary';
    return 'neutral';
  }

  protected evalTone(evalStatus: string): 'success' | 'danger' | 'neutral' {
    if (evalStatus === 'Passed') return 'success';
    if (evalStatus === 'Failed') return 'danger';
    return 'neutral';
  }

  protected reportTone(status: string): 'danger' | 'warm' | 'success' | 'neutral' {
    if (status === 'Open') return 'danger';
    if (status === 'Reviewed') return 'warm';
    if (status === 'Resolved') return 'success';
    return 'neutral';
  }

  private showError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedbackMessage.set(extractApiError(err, 'Operation failed.'));
  }
}
