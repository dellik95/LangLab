import { rxResource } from '@angular/core/rxjs-interop';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, linkedSignal, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiInput,
  UiSelect,
  UiSelectOption,
  UiStatCard,
} from '../../../shared/ui';
import { AdminAiApiService } from './admin-ai-api.service';
import { AdminAiSelection } from './admin-ai-selection';
import { adminList, AdminPager } from '../admin-list';

function csvCell(value: string | number | null | undefined): string {
  const str = String(value ?? '');
  return /[",\r\n]/.test(str) ? `"${str.replace(/"/g, '""')}"` : str;
}

@Component({
  selector: 'll-ai-logs',
  imports: [
    UiAlert,
    UiButton,
    UiSelect,
    UiInput,
    UiStatCard,
    UiIcon,
    UiCard,
    UiBadge,
    AdminPager,
    TranslatePipe,
    DatePipe,
    DecimalPipe,
  ],
  templateUrl: './ai-logs.html',
})
export class AiLogs {
  private readonly api = inject(AdminAiApiService);
  private readonly i18n = inject(I18nStore);
  private readonly destroy = inject(DestroyRef);
  protected readonly selection = inject(AdminAiSelection);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly agentFilterOptions = this.selection.agentFilterOptions;
  private readonly languages = inject(LanguageRegistryStore);

  protected readonly logsPeriod = signal<string>('30d');
  protected readonly logsAgentFilter = signal<string>('all');
  protected readonly logsLangFilter = signal<string>('all');
  protected readonly logsStatusFilter = signal<string>('all');
  protected readonly logsTraceSearch = linkedSignal({
    source: this.selection.selectedTraceId,
    computation: (trace) => trace,
  });
  protected readonly copiedTraceId = signal<string | null>(null);

  protected readonly periodOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '7d', label: this.i18n.translate('controls.days', { count: 7 }) },
    { value: '30d', label: this.i18n.translate('controls.days', { count: 30 }) },
    { value: '90d', label: this.i18n.translate('controls.days', { count: 90 }) },
  ]);

  protected readonly statusFilterOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('controls.allStatus') },
    { value: 'Succeeded', label: 'Succeeded' },
    { value: 'ProviderError', label: 'ProviderError' },
    { value: 'TimedOut', label: 'TimedOut' },
    { value: 'RateLimited', label: 'RateLimited' },
    { value: 'Moderated', label: 'Moderated' },
    { value: 'SchemaInvalid', label: 'SchemaInvalid' },
  ]);

  protected readonly languageOptions = this.languages.languageOptions;

  protected readonly languageFilterOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('controls.allLanguages') },
    ...this.languageOptions(),
  ]);

  protected readonly usageResource = rxResource({
    params: () => ({
      period: this.logsPeriod() as '7d' | '30d' | '90d',
      agentKey: this.logsAgentFilter(),
      targetLanguage: this.logsLangFilter(),
    }),
    stream: ({ params }) =>
      this.api.getUsageSummary(params.period, params.agentKey, params.targetLanguage),
  });

  protected readonly usageSummary = computed(() =>
    this.usageResource.hasValue() ? this.usageResource.value() : null,
  );

  protected readonly recentDailySeries = computed(() => {
    const series = this.usageSummary()?.dailySeries ?? [];
    return series.length > 21 ? series.slice(series.length - 21) : series;
  });

  protected readonly maxDailyRequests = computed(() =>
    Math.max(1, ...this.recentDailySeries().map((pt) => pt.requests)),
  );

  protected readonly logs = adminList(
    () => ({
      period: this.logsPeriod(),
      agentKey: this.logsAgentFilter(),
      targetLanguage: this.logsLangFilter(),
      status: this.logsStatusFilter(),
      traceId: this.logsTraceSearch().trim(),
    }),
    (params) => this.api.queryLogs(params),
  );

  protected barHeight(requests: number): number {
    return Math.max(8, Math.round((requests / this.maxDailyRequests()) * 100));
  }

  protected async copyTrace(traceId: string): Promise<void> {
    if (!traceId || typeof navigator === 'undefined' || !navigator.clipboard) return;
    try {
      await navigator.clipboard.writeText(traceId);
      this.copiedTraceId.set(traceId);
      setTimeout(() => {
        if (!this.destroy.destroyed && this.copiedTraceId() === traceId) {
          this.copiedTraceId.set(null);
        }
      }, 1500);
    } catch {
      // Ignore clipboard permission denials.
    }
  }

  protected exportCsv(): void {
    const items = this.logs.result()?.items ?? [];
    if (items.length === 0 || typeof document === 'undefined') return;
    const header = [
      'traceId',
      'agentKey',
      'provider',
      'model',
      'targetLanguage',
      'levelCode',
      'inputTokens',
      'outputTokens',
      'costUsd',
      'durationMs',
      'status',
      'errorCode',
      'createdAtUtc',
    ];
    const lines = [
      header.join(','),
      ...items.map((r) =>
        [
          r.traceId,
          r.agentKey,
          r.provider,
          r.model,
          r.targetLanguage,
          r.levelCode,
          r.inputTokens,
          r.outputTokens,
          r.costUsd,
          r.durationMs,
          r.status,
          r.errorCode ?? '',
          r.createdAtUtc,
        ]
          .map(csvCell)
          .join(','),
      ),
    ];
    const blob = new Blob([lines.join('\n')], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = `langlab-ai-logs-${this.logsPeriod()}.csv`;
    link.click();
    URL.revokeObjectURL(url);
  }

  reload() {
    this.usageResource.reload();
    this.logs.reload();
  }
}
