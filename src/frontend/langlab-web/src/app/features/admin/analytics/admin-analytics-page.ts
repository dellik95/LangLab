import { I18nStore } from '../../../core/i18n/i18n.store';
import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiPageHeader,
  UiSelect,
  UiSelectOption,
  UiStateBox,
} from '../../../shared/ui';
import { AdminAnalyticsApiService } from './admin-analytics-api.service';

@Component({
  selector: 'll-admin-analytics-page',
  imports: [DecimalPipe, TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiPageHeader, UiSelect, UiStateBox],
  template: `
    <section class="space-y-6 pb-10">
      <ll-page-header [title]="'nav.adminAnalytics' | t" [subtitle]="'admin.analyticsSubtitle' | t">
        <ll-icon headerIcon name="bar-chart" [size]="22" />

        <div headerActions class="flex flex-wrap items-center gap-2">
          <div class="inline-flex rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-1" role="group" [attr.aria-label]="'controls.period' | t">
            @for (p of periods; track p) {
              <button
                type="button"
                (click)="period.set(p)"
                [attr.aria-pressed]="period() === p"
                [class]="
                  period() === p
                    ? 'rounded-lg bg-[var(--color-primary)] px-3 py-1 text-xs font-bold text-white cursor-pointer'
                    : 'rounded-lg px-3 py-1 text-xs font-semibold text-[var(--color-text-secondary)] hover:text-[var(--color-text-primary)] cursor-pointer'
                "
              >
                {{ p }}
              </button>
            }
          </div>

          <div class="w-44">
            <ll-select
              size="sm"
              icon="globe"
              [options]="languageSelectOptions()"
              [(value)]="targetLanguage"
              [ariaLabel]="'admin.courseTargetLanguage' | t"
            />
          </div>

          <ll-button variant="secondary" size="sm" (clicked)="analyticsResource.reload()">
            <ll-icon name="refresh" [size]="14" />
            {{ 'common.refresh' | t }}
          </ll-button>
        </div>
      </ll-page-header>

      @if (analyticsResource.isLoading()) {
        <ll-state-box kind="loading" [title]="'common.loading' | t" />
      } @else if (analyticsResource.error()) {
        <ll-state-box
          kind="error"
          [title]="'common.errorGeneric' | t"
          [actionLabel]="'common.retry' | t"
          (action)="analyticsResource.reload()"
        />
      } @else if (analytics(); as data) {
        <!-- KPI Grid with % Deltas -->
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-5">
          @for (kpi of data.kpis; track kpi.key) {
            <ll-card padding="md">
              <div class="space-y-1.5">
                <div class="flex items-center justify-between gap-2">
                  <span class="text-xs font-semibold text-[var(--color-text-secondary)]">
                    {{ ('admin.kpi_' + kpi.key) | t }}
                  </span>
                  @if (kpi.deltaPercent !== null) {
                    <ll-badge [tone]="kpi.deltaPercent > 0 ? 'success' : kpi.deltaPercent < 0 ? 'danger' : 'neutral'">
                      {{ kpi.deltaPercent > 0 ? '+' : '' }}{{ kpi.deltaPercent }}%
                    </ll-badge>
                  }
                </div>
                <div class="text-2xl font-extrabold text-[var(--color-text-primary)]">
                  @if (kpi.key === 'aiCostUsd') {
                    \${{ kpi.value | number : '1.2-4' : formatLocale() }}
                  } @else if (kpi.key === 'billingRevenueEur') {
                    €{{ kpi.value | number : '1.2-2' : formatLocale() }}
                  } @else if (kpi.key === 'avgPracticeScore') {
                    {{ kpi.value }}%
                  } @else {
                    {{ kpi.value | number : undefined : formatLocale() }}
                  }
                </div>
              </div>
            </ll-card>
          }
        </div>

        <!-- Daily Activity Bar Chart + Accessible Data Table Toggle (WCAG AA) -->
        <ll-card padding="lg">
          <div class="space-y-4">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                {{ 'admin.dailyActivityTitle' | t }} ({{ data.period }})
              </h2>
              <button
                type="button"
                (click)="showSeriesTable.set(!showSeriesTable())"
                [attr.aria-expanded]="showSeriesTable()"
                class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3 py-1.5 text-xs font-bold text-[var(--color-text-primary)] hover:border-[var(--color-primary)] cursor-pointer"
              >
                {{ showSeriesTable() ? ('admin.showChartView' | t) : ('admin.showAccessibleTable' | t) }}
              </button>
            </div>

            @if (!showSeriesTable()) {
              <div class="w-full overflow-x-auto">
                <div class="flex items-end gap-1.5 h-44 min-w-[420px] pt-4 pb-2" role="img" [attr.aria-label]="'admin.dailyActivityTitle' | t">
                  @for (pt of recentSeries(); track pt.date) {
                    <div class="flex-1 flex flex-col items-center gap-1 h-full justify-end">
                      <div
                        class="w-full max-w-6 rounded-t-md bg-[var(--color-primary)] transition-all"
                        [style.height.%]="barHeight(pt.activeLearners + pt.registrations + pt.completedPractice)"
                        [title]="'admin.analyticsPoint' | t : {
                          date: pt.date, active: pt.activeLearners.toLocaleString(formatLocale()),
                          practice: pt.completedPractice.toLocaleString(formatLocale()),
                          newUsers: pt.registrations.toLocaleString(formatLocale())
                        }"
                      ></div>
                      <span class="text-[10px] text-[var(--color-text-muted)]">{{ pt.date.slice(5) }}</span>
                    </div>
                  }
                </div>
              </div>
            } @else {
              <div class="overflow-x-auto">
                <table class="w-full text-left text-xs">
                  <caption class="sr-only">{{ 'admin.dailyActivityTitle' | t }}</caption>
                  <thead class="border-b border-[var(--color-border)] uppercase text-[var(--color-text-secondary)]">
                    <tr>
                      <th scope="col" class="py-2 pr-4">{{ 'controls.date' | t }}</th>
                      <th scope="col" class="py-2 pr-4">{{ 'controls.newUsers' | t }}</th>
                      <th scope="col" class="py-2 pr-4">{{ 'controls.active' | t }}</th>
                      <th scope="col" class="py-2 pr-4">{{ 'controls.lessonsDone' | t }}</th>
                      <th scope="col" class="py-2">{{ 'controls.sessions' | t }}</th>
                    </tr>
                  </thead>
                  <tbody class="divide-y divide-[var(--color-border)]">
                    @for (pt of recentSeries(); track pt.date) {
                      <tr>
                        <td class="py-2 pr-4 font-mono">{{ pt.date }}</td>
                        <td class="py-2 pr-4">{{ pt.registrations }}</td>
                        <td class="py-2 pr-4">{{ pt.activeLearners }}</td>
                        <td class="py-2 pr-4">{{ pt.completedLessons }}</td>
                        <td class="py-2">{{ pt.completedPractice }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </div>
        </ll-card>

        <div class="grid gap-6 lg:grid-cols-12">
          <!-- CEFR Distribution with GDPR n < 5 Suppression (#44) -->
          <div class="lg:col-span-5">
            <ll-card padding="lg">
              <div class="space-y-4">
                <div class="flex items-center justify-between gap-2">
                  <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                    {{ 'admin.levelDistTitle' | t }}
                  </h2>
                  <ll-badge tone="neutral">n &lt; {{ data.suppressionThreshold }} GDPR</ll-badge>
                </div>

                <ll-alert tone="info" [message]="'admin.cohortSuppressionNote' | t" />

                <div class="space-y-3">
                  @for (cohort of data.cefrDistribution; track cohort.levelCode) {
                    <div class="space-y-1">
                      <div class="flex items-center justify-between text-xs font-bold">
                        <span>{{ cohort.levelCode }}</span>
                        @if (cohort.suppressed) {
                          <span class="text-[var(--color-text-muted)] italic">
                            &lt; {{ data.suppressionThreshold }} ({{ 'admin.suppressedLabel' | t }})
                          </span>
                        } @else {
                          <span>{{ cohort.count ?? 0 }} ({{ cohort.sharePercent ?? 0 }}%)</span>
                        }
                      </div>
                      <div class="h-2 rounded-full bg-[var(--color-surface-subtle)] overflow-hidden">
                        <div
                          class="h-full rounded-full bg-[var(--color-primary)]"
                          [style.width.%]="cohort.suppressed ? 4 : (cohort.sharePercent ?? 0)"
                        ></div>
                      </div>
                    </div>
                  }
                </div>
              </div>
            </ll-card>
          </div>

          <!-- Top Courses & AI Agent Usage -->
          <div class="lg:col-span-7 space-y-6">
            <ll-card padding="lg">
              <div class="space-y-3">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                  {{ 'admin.topCoursesTitle' | t }}
                </h2>
                <div class="overflow-x-auto">
                  <table class="w-full text-left text-xs sm:text-sm">
                    <caption class="sr-only">{{ 'admin.topCoursesTitle' | t }}</caption>
                    <thead class="border-b border-[var(--color-border)] text-xs uppercase text-[var(--color-text-secondary)]">
                      <tr>
                        <th scope="col" class="py-2 pr-3">{{ 'controls.course' | t }}</th>
                        <th scope="col" class="py-2 pr-3">{{ 'controls.level' | t }}</th>
                        <th scope="col" class="py-2 pr-3">{{ 'controls.enrollments' | t }}</th>
                        <th scope="col" class="py-2">{{ 'controls.completion' | t }}</th>
                      </tr>
                    </thead>
                    <tbody class="divide-y divide-[var(--color-border)]">
                      @for (c of data.topCourses; track c.courseId) {
                        <tr>
                          <td class="py-2.5 pr-3 font-bold">{{ c.title }}</td>
                          <td class="py-2.5 pr-3"><ll-badge tone="primary">{{ c.levelCode }}</ll-badge></td>
                          <td class="py-2.5 pr-3">{{ c.enrollments }}</td>
                          <td class="py-2.5 font-semibold">{{ c.completionRatePercent }}%</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              </div>
            </ll-card>

            <ll-card padding="lg">
              <div class="space-y-3">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                  {{ 'admin.aiUsageSummaryTitle' | t }}
                </h2>
                @if (data.aiByAgent.length === 0) {
                  <p class="text-xs text-[var(--color-text-secondary)]">{{ 'common.noResults' | t }}</p>
                } @else {
                  <div class="overflow-x-auto">
                    <table class="w-full text-left text-xs sm:text-sm">
                      <caption class="sr-only">{{ 'admin.aiUsageSummaryTitle' | t }}</caption>
                      <thead class="border-b border-[var(--color-border)] text-xs uppercase text-[var(--color-text-secondary)]">
                        <tr>
                          <th scope="col" class="py-2 pr-3">{{ 'controls.agent' | t }}</th>
                          <th scope="col" class="py-2 pr-3">{{ 'controls.requests' | t }}</th>
                          <th scope="col" class="py-2 pr-3">{{ 'controls.tokens' | t }}</th>
                          <th scope="col" class="py-2 pr-3">{{ 'controls.cost' | t }}</th>
                          <th scope="col" class="py-2">{{ 'controls.avg' | t }}</th>
                        </tr>
                      </thead>
                      <tbody class="divide-y divide-[var(--color-border)]">
                        @for (a of data.aiByAgent; track a.agentKey) {
                          <tr>
                            <td class="py-2 pr-3 font-bold">{{ a.agentKey }}</td>
                            <td class="py-2 pr-3">{{ a.requests }}</td>
                            <td class="py-2 pr-3">{{ a.totalTokens | number : undefined : formatLocale() }}</td>
                            <td class="py-2 pr-3">\${{ a.estimatedCostUsd | number : '1.4-4' : formatLocale() }}</td>
                            <td class="py-2">{{ roundLatency(a.averageLatencyMs) | number : undefined : formatLocale() }} {{ 'admin.msUnit' | t }}</td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              </div>
            </ll-card>
          </div>
        </div>
      }
    </section>
  `,
})
export class AdminAnalyticsPage {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly api = inject(AdminAnalyticsApiService);
  protected readonly languages = inject(LanguageRegistryStore);

  protected readonly periods = ['7d', '30d', '90d'] as const;
  protected readonly period = signal<string>('30d');
  protected readonly targetLanguage = signal<string>('all');
  protected readonly showSeriesTable = signal(false);

  protected readonly analyticsResource = resource({
    params: () => ({ period: this.period(), lang: this.targetLanguage() }),
    loader: ({ params }) => firstValueFrom(this.api.getOverview(params.period, params.lang)),
  });

  protected readonly analytics = computed(() => this.analyticsResource.value() ?? null);

  protected readonly languageSelectOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('catalog.allLanguages') },
    ...this.languages.languages().map((l) => ({ value: l.code, label: `${l.nativeName} (${l.code})` })),
  ]);

  protected roundLatency(value: number): number {
    return Math.round(value);
  }

  protected readonly recentSeries = computed(() => {
    const all = this.analytics()?.dailySeries ?? [];
    return all.length > 14 ? all.slice(all.length - 14) : all;
  });

  private readonly maxBarValue = computed(() => {
    const vals = this.recentSeries().map(
      (p) => p.activeLearners + p.registrations + p.completedPractice,
    );
    return Math.max(1, ...vals);
  });

  protected barHeight(value: number): number {
    return Math.max(4, Math.round((value / this.maxBarValue()) * 100));
  }
}
