import { DatePipe } from '@angular/common';
import { Component, computed, inject, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { ContentIssueReportDto } from '../../../core/content/lesson-reports-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiSelect,
  type UiSelectOption,
  UiStatCard,
} from '../../../shared/ui';
import { PendingRows } from '../pending-rows';
import { ContentOperationsApiService } from './content-operations-api.service';

export interface ContentOpsFeedbackEvent {
  readonly tone: 'success' | 'error' | 'info';
  readonly message: string;
}

@Component({
  selector: 'll-content-qa-tab',
  imports: [
    DatePipe,
    RouterLink,
    TranslatePipe,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    UiSelect,
    UiStatCard,
  ],
  template: `
    <div class="space-y-6">
      @if (health(); as h) {
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <ll-stat-card [value]="h.totalLessons" [label]="'admin.lessonsTitle' | t" tone="primary">
            <ll-icon statIcon name="book-open" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="h.lessonsWithHandbookBlocks" [label]="'admin.cmsWithBlocksKpi' | t" tone="success">
            <ll-icon statIcon name="layers" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="h.inReviewLessons" [label]="'admin.cmsInReviewKpi' | t" tone="sky">
            <ll-icon statIcon name="eye" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="h.openIssueReports" [label]="'admin.cmsOpenReportsKpi' | t" tone="warm">
            <ll-icon statIcon name="flag" [size]="20" />
          </ll-stat-card>
        </div>
      }

      <ll-card>
        <div class="space-y-4">
          <div class="flex flex-wrap items-center justify-between gap-3">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="flag" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'admin.cmsStudentReportsTitle' | t }}
            </h2>
            <div class="w-44">
              <ll-select size="sm" icon="filter" [options]="reportStatusOptions()" [(value)]="reportStatusFilter" />
            </div>
          </div>

          <div class="space-y-3">
            @for (rep of reports(); track rep.id) {
              <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2">
                <div class="flex flex-wrap items-center justify-between gap-2">
                  <div class="flex flex-wrap items-center gap-2 text-xs">
                    <ll-badge tone="primary">{{ rep.category }}</ll-badge>
                    <span class="font-bold text-[var(--color-text-primary)]">{{ rep.lessonTitle }}</span>
                    <span class="text-[var(--color-text-secondary)]">({{ rep.courseTitle }})</span>
                  </div>
                  <ll-badge [tone]="rep.status === 'Open' ? 'danger' : rep.status === 'Resolved' ? 'success' : 'neutral'" [dot]="true">
                    {{ rep.status }}
                  </ll-badge>
                </div>
                <p class="text-sm text-[var(--color-text-primary)]">{{ rep.description }}</p>
                <div class="flex flex-wrap items-center justify-between gap-2 pt-2 border-t border-[var(--color-border)]">
                  <span class="text-xs text-[var(--color-text-muted)]">{{ rep.createdAtUtc | date: 'short' : undefined : formatLocale() }}</span>
                  <div class="flex items-center gap-1.5">
                    <ll-button size="sm" variant="secondary" [disabled]="pending.has(rep.id)" (clicked)="updateReport(rep, 'InProgress')">
                      {{ 'controls.inProgress' | t }}
                    </ll-button>
                    <ll-button size="sm" variant="primary" [disabled]="pending.has(rep.id)" (clicked)="updateReport(rep, 'Resolved')">
                      {{ 'controls.resolved' | t }}
                    </ll-button>
                    <ll-button size="sm" variant="ghost" [disabled]="pending.has(rep.id)" (clicked)="updateReport(rep, 'Dismissed')">
                      {{ 'controls.dismissed' | t }}
                    </ll-button>
                  </div>
                </div>
              </div>
            } @empty {
              <p class="py-6 text-center text-sm text-[var(--color-text-muted)]">
                {{ 'common.noResults' | t }}
              </p>
            }
          </div>
        </div>
      </ll-card>

      @if ((health()?.attentionItems?.length ?? 0) > 0) {
        <ll-card>
          <div class="space-y-3">
            <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="alert-triangle" [size]="16" class="text-[var(--color-warning)]" />
              {{ 'admin.cmsAttentionLessonsTitle' | t }}
            </h3>
            <div class="space-y-2">
              @for (item of health()!.attentionItems; track item.lessonId) {
                <div class="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] px-3 py-2 text-xs">
                  <div>
                    <a [routerLink]="['/admin/courses', item.courseId]" class="font-bold text-[var(--color-primary)] hover:underline">
                      {{ item.courseTitle }}
                    </a>
                    <span class="mx-1.5 text-[var(--color-text-muted)]">/</span>
                    <span class="font-semibold">{{ item.lessonTitle }}</span>
                  </div>
                  <div class="flex items-center gap-1.5">
                    @for (miss of item.missingFields; track miss) {
                      <ll-badge tone="warning">missing: {{ miss }}</ll-badge>
                    }
                  </div>
                </div>
              }
            </div>
          </div>
        </ll-card>
      }
    </div>
  `,
})
export class ContentQaTab {
  private readonly i18n = inject(I18nStore);
  private readonly contentOperationsApi = inject(ContentOperationsApiService);

  readonly feedback = output<ContentOpsFeedbackEvent>();

  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly reportStatusFilter = signal('all');
  protected readonly pending = new PendingRows();

  protected readonly reportStatusOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('controls.allStatus') },
    { value: 'Open', label: 'Open' },
    { value: 'InProgress', label: 'InProgress' },
    { value: 'Resolved', label: 'Resolved' },
    { value: 'Dismissed', label: 'Dismissed' },
  ]);

  private readonly healthResource = rxResource({
    stream: () => this.contentOperationsApi.getContentHealth('all'),
  });

  private readonly reportsResource = rxResource({
    params: () => this.reportStatusFilter(),
    stream: ({ params }) => this.contentOperationsApi.queryContentReports({ status: params }),
  });

  protected readonly health = computed(() => (this.healthResource.hasValue() ? this.healthResource.value() : null));
  protected readonly reports = computed(() => (this.reportsResource.hasValue() ? this.reportsResource.value().items : []));

  protected async updateReport(rep: ContentIssueReportDto, status: string): Promise<void> {
    if (!this.pending.start(rep.id)) return;
    try {
      await firstValueFrom(this.contentOperationsApi.updateContentReportStatus(rep.id, status, null));
      this.reportsResource.reload();
      this.healthResource.reload();
    } catch (error) {
      this.feedback.emit({
        tone: 'error',
        message: extractApiError(error, this.i18n.translate('common.errorGeneric')),
      });
    } finally {
      this.pending.finish(rep.id);
    }
  }
}
