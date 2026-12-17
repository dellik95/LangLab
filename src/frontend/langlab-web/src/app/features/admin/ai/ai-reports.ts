import { PendingRows } from '../pending-rows';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiSelect,
  UiSelectOption,
} from '../../../shared/ui';
import { AdminAiApiService, AdminAiSafetyReportDto } from './admin-ai-api.service';
import { AdminAiSelection } from './admin-ai-selection';
import { adminList, AdminPager } from '../admin-list';

@Component({
  selector: 'll-ai-reports',
  imports: [
    UiAlert,
    UiSelect,
    UiCard,
    UiIcon,
    UiBadge,
    UiButton,
    AdminPager,
    TranslatePipe,
    DatePipe,
  ],
  templateUrl: './ai-reports.html',
})
export class AiReports {
  private readonly api = inject(AdminAiApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly agentFilterOptions = inject(AdminAiSelection).agentFilterOptions;
  protected readonly reportsStatusFilter = signal<string>('all');
  protected readonly reportsAgentFilter = signal<string>('all');
  protected readonly feedbackMessage = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  protected readonly reportStatusFilterOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('controls.allStatus') },
    { value: 'Open', label: 'Open' },
    { value: 'Reviewed', label: 'Reviewed' },
    { value: 'Resolved', label: 'Resolved' },
    { value: 'Dismissed', label: 'Dismissed' },
  ]);

  protected reportTone(status: string): 'danger' | 'warm' | 'success' | 'neutral' {
    if (status === 'Open') return 'danger';
    if (status === 'Reviewed') return 'warm';
    if (status === 'Resolved') return 'success';
    return 'neutral';
  }

  protected readonly pending = new PendingRows();
  protected readonly reports = adminList(
    () => ({
      status: this.reportsStatusFilter(),
      agentKey: this.reportsAgentFilter(),
    }),
    (params) => this.api.querySafetyReports(params),
  );

  reload() {
    this.reports.reload();
  }

  protected async setReportStatus(rep: AdminAiSafetyReportDto, status: string) {
    if (rep.status === status || !this.pending.start(rep.id)) return;
    this.feedbackMessage.set(null);
    try {
      await firstValueFrom(this.api.updateSafetyReportStatus(rep.id, status, null));
      this.reload();
    } catch (error) {
      this.feedbackTone.set('error');
      this.feedbackMessage.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.pending.finish(rep.id);
    }
  }
}
