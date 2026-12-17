import { rxResource } from '@angular/core/rxjs-interop';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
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
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly agentFilterOptions = inject(AdminAiSelection).agentFilterOptions;
  private readonly languages = inject(LanguageRegistryStore);
  protected readonly logsPeriod = signal<string>('30d');
  protected readonly logsAgentFilter = signal<string>('all');
  protected readonly logsLangFilter = signal<string>('all');
  protected readonly logsTraceSearch = signal<string>('');
  protected readonly periodOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '7d', label: this.i18n.translate('controls.days', { count: 7 }) },
    { value: '30d', label: this.i18n.translate('controls.days', { count: 30 }) },
    { value: '90d', label: this.i18n.translate('controls.days', { count: 90 }) },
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

  protected readonly logs = adminList(
    () => ({
      period: this.logsPeriod(),
      agentKey: this.logsAgentFilter(),
      targetLanguage: this.logsLangFilter(),
      traceId: this.logsTraceSearch().trim(),
    }),
    (params) => this.api.queryLogs(params),
  );

  reload() {
    this.usageResource.reload();
    this.logs.reload();
  }
}
