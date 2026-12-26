import { Component, computed, inject, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import {
  type SystemJobRunDto,
  SystemOperationsApiService,
} from '../../../core/admin/system-operations-api.service';
import { extractApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCard, UiConfirmDialog, UiIcon } from '../../../shared/ui';
import { PendingRows } from '../pending-rows';

export interface SystemOpsFeedbackEvent {
  readonly tone: 'success' | 'error' | 'info';
  readonly message: string | null;
}

@Component({
  selector: 'll-system-jobs-tab',
  imports: [TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiConfirmDialog, UiIcon],
  template: `
    <ll-card>
      <div class="space-y-3">
        <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
          <ll-icon name="cpu" [size]="17" class="text-[var(--color-primary)]" />
          {{ 'm4.systemJobsTitle' | t }}
        </h2>
        @if (jobsResource.error()) {
          <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
        } @else {
          <div class="space-y-2">
            @for (job of jobs(); track job.id) {
              <div
                class="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] p-3 text-xs"
              >
                <div class="space-y-0.5 min-w-0">
                  <div class="flex flex-wrap items-center gap-2">
                    <span class="font-extrabold text-[var(--color-text-primary)]">
                      {{ job.jobType }}
                    </span>
                    <ll-badge
                      [tone]="
                        job.status === 'Succeeded'
                          ? 'success'
                          : job.status === 'Failed'
                            ? 'danger'
                            : 'warning'
                      "
                      [dot]="true"
                    >
                      {{ job.status }}
                    </ll-badge>
                    <ll-badge tone="neutral">attempt #{{ job.attempt }}</ll-badge>
                  </div>
                  <div class="font-mono text-[11px] text-[var(--color-text-secondary)]">
                    key: {{ job.businessKey }} · trace: {{ job.traceId }}
                  </div>
                  @if (job.errorMessage) {
                    <div class="text-[var(--color-danger)]">{{ job.errorMessage }}</div>
                  }
                </div>
                <ll-button
                  size="sm"
                  variant="secondary"
                  [disabled]="pending.has(job.id) || job.status !== 'Failed'"
                  (clicked)="jobToRetry.set(job)"
                >
                  <ll-icon name="rotate-ccw" [size]="13" />
                  {{ 'm4.retryJobBtn' | t }}
                </ll-button>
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

    <ll-confirm-dialog
      [open]="jobToRetry() !== null"
      [title]="'admin.confirmActionTitle' | t"
      [message]="retryJobMessage()"
      [confirmLabel]="'m4.retryJobBtn' | t"
      [cancelLabel]="'common.cancel' | t"
      [loading]="jobToRetry() !== null && pending.has(jobToRetry()!.id)"
      (confirmed)="confirmRetryJob()"
      (cancelled)="jobToRetry.set(null)"
    />
  `,
})
export class SystemJobsTab {
  private readonly i18n = inject(I18nStore);
  private readonly api = inject(SystemOperationsApiService);

  readonly feedback = output<SystemOpsFeedbackEvent>();

  protected readonly pending = new PendingRows();
  protected readonly jobToRetry = signal<SystemJobRunDto | null>(null);

  protected readonly retryJobMessage = computed(() => {
    const job = this.jobToRetry();
    if (!job) return '';
    const question =
      job.errorMessage === 'DeliveryUncertain' ? 'editor.retryUncertainEmail' : 'editor.retryJob';
    return this.i18n.translate(question, { key: job.businessKey });
  });

  protected readonly jobsResource = rxResource({
    stream: () => this.api.listSystemJobs(30),
  });
  protected readonly jobs = computed(() =>
    this.jobsResource.hasValue() ? this.jobsResource.value() : [],
  );

  reload(): void {
    this.jobsResource.reload();
  }

  protected async confirmRetryJob(): Promise<void> {
    const job = this.jobToRetry();
    if (!job || job.status !== 'Failed' || this.pending.has(job.id)) return;
    if (!this.pending.start(job.id)) return;
    this.feedback.emit({ tone: 'info', message: null });
    try {
      const res = await firstValueFrom(this.api.retrySystemJob(job.id));
      this.jobToRetry.set(null);
      this.jobsResource.reload();
      this.feedback.emit({
        tone: 'success',
        message: res.wasIdempotentNoOp
          ? this.i18n.translate('notices.jobDone', { key: res.businessKey })
          : this.i18n.translate('notices.retried', { key: res.businessKey, count: res.attempt }),
      });
    } catch (err: unknown) {
      this.jobToRetry.set(null);
      this.feedback.emit({
        tone: 'error',
        message: extractApiError(err, this.i18n.translate('common.errorGeneric')),
      });
    } finally {
      this.pending.finish(job.id);
    }
  }
}
