import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { SystemOperationsApiService } from '../../../core/admin/system-operations-api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { UiBadge, UiButton, UiCard, UiIcon, UiPageHeader, UiStatCard } from '../../../shared/ui';
import { AdminAiApiService } from '../ai/admin-ai-api.service';
import { AdminAnalyticsApiService } from '../analytics/admin-analytics-api.service';
import { AdminCoursesApiService } from '../courses/admin-courses-api.service';
import { DEPENDENCY_HEALTH_TONES, dependencyStatusLabelKey } from '../health-tones';

@Component({
  selector: 'll-admin-overview-page',
  imports: [RouterLink, TranslatePipe, UiBadge, UiButton, UiCard, UiIcon, UiPageHeader, UiStatCard],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'admin.overviewTitle' | t"
        [subtitle]="'admin.overviewSubtitle' | t"
      >
        <ll-icon headerIcon name="home" [size]="22" />
        <div headerActions class="flex flex-wrap items-center gap-2">
          <ll-button variant="secondary" size="sm" (clicked)="reloadAll()">
            <ll-icon name="refresh" [size]="14" />
            {{ 'common.refresh' | t }}
          </ll-button>
          <a
            routerLink="/admin/ai"
            [queryParams]="{ tab: 'playground' }"
            class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2 text-xs font-semibold text-[var(--color-text-primary)] hover:border-[var(--color-primary)] transition-colors"
          >
            <ll-icon name="terminal" [size]="14" />
            {{ 'admin.aiPlaygroundTitle' | t }}
          </a>
          <a
            routerLink="/admin/courses"
            class="inline-flex items-center gap-1.5 rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] px-3.5 py-2 text-xs font-semibold text-white shadow-sm hover:opacity-95"
          >
            <ll-icon name="plus" [size]="14" />
            {{ 'admin.newCourse' | t }}
          </a>
        </div>
      </ll-page-header>

      <!-- Live System Health & AI Runtime Status Strip -->
      @if (health() || aiRuntime()) {
        <ll-card>
          <div class="flex flex-wrap items-center justify-between gap-3 text-xs">
            <div class="flex flex-wrap items-center gap-2">
              <span class="font-extrabold uppercase tracking-wide text-[var(--color-text-secondary)] flex items-center gap-1.5">
                <ll-icon name="activity" [size]="14" class="text-[var(--color-primary)]" />
                {{ 'admin.overviewLiveStatus' | t }}
              </span>
              @if (aiRuntime(); as rt) {
                <ll-badge tone="primary" [dot]="true">
                  AI: {{ rt.activeProvider }} · {{ rt.defaultModel }}
                </ll-badge>
              }
              @for (dep of primaryDependencies(); track dep.name) {
                <ll-badge [tone]="healthTones[dep.status]" [dot]="true">
                  {{ dep.name }} · {{ statusLabelKey(dep.status) | t }}
                </ll-badge>
              }
            </div>
            <div class="flex items-center gap-3">
              <a
                routerLink="/admin/ai"
                [queryParams]="{ tab: 'models' }"
                class="font-semibold text-[var(--color-primary)] hover:underline"
              >
                {{ 'admin.settingsTabAi' | t }}
              </a>
              <a
                routerLink="/admin/system"
                class="font-semibold text-[var(--color-primary)] hover:underline"
              >
                {{ 'nav.adminSystemOps' | t }}
              </a>
            </div>
          </div>
        </ll-card>
      }

      <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <ll-stat-card [value]="totalUsers()" [label]="'nav.adminUsers' | t" tone="primary">
          <ll-icon statIcon name="users" [size]="20" />
        </ll-stat-card>

        <ll-stat-card [value]="totalCourses()" [label]="'nav.adminCourses' | t" tone="sky">
          <ll-icon statIcon name="book-open" [size]="20" />
        </ll-stat-card>

        <ll-stat-card [value]="publishedCourses()" [label]="'admin.statusPublished' | t" tone="success">
          <ll-icon statIcon name="check" [size]="20" />
        </ll-stat-card>

        <ll-stat-card [value]="completedPractice()" [label]="'admin.kpi_completedPractice' | t" tone="warm">
          <ll-icon statIcon name="clock" [size]="20" />
        </ll-stat-card>
      </div>

      <!-- Real Live Analytics Row -->
      @if (analytics(); as data) {
        <div class="grid gap-5 lg:grid-cols-12">
          <div class="lg:col-span-7">
            <ll-card>
              <div class="space-y-4">
                <div class="flex items-center justify-between">
                  <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                    {{ 'admin.dailyActivityTitle' | t }} (14d)
                  </h2>
                  <a routerLink="/admin/analytics" class="text-xs font-bold text-[var(--color-primary)] hover:underline">
                    {{ 'nav.adminAnalytics' | t }} →
                  </a>
                </div>

                <div class="flex items-end gap-1.5 h-36 pt-2" role="img" [attr.aria-label]="'admin.dailyActivityTitle' | t">
                  @for (pt of recentSeries(); track pt.date) {
                    <div class="flex-1 flex flex-col items-center gap-1 h-full justify-end">
                      <div
                        class="w-full max-w-5 rounded-t-md bg-[var(--color-primary)]"
                        [style.height.%]="barHeight(pt.activeLearners + pt.registrations + pt.completedPractice)"
                      ></div>
                      <span class="text-[10px] text-[var(--color-text-muted)]">{{ pt.date.slice(8) }}</span>
                    </div>
                  }
                </div>
              </div>
            </ll-card>
          </div>

          <div class="lg:col-span-5">
            <ll-card>
              <div class="space-y-3">
                <div class="flex items-center justify-between">
                  <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                    {{ 'admin.levelDistTitle' | t }}
                  </h2>
                  <ll-badge tone="neutral">n &lt; {{ data.suppressionThreshold }}</ll-badge>
                </div>

                <ul class="space-y-2 text-xs font-semibold">
                  @for (cohort of data.cefrDistribution; track cohort.levelCode) {
                    <li class="flex items-center justify-between">
                      <span>{{ cohort.levelCode }}</span>
                      @if (cohort.suppressed) {
                        <span class="text-[var(--color-text-muted)] italic">&lt; {{ data.suppressionThreshold }}</span>
                      } @else {
                        <span class="text-[var(--color-text-secondary)]">{{ cohort.count ?? 0 }} ({{ cohort.sharePercent ?? 0 }}%)</span>
                      }
                    </li>
                  }
                </ul>
              </div>
            </ll-card>
          </div>
        </div>
      }

      <!-- Command Center Quick Navigation Grid -->
      <div class="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
        <ll-card>
          <div class="space-y-3">
            <div class="flex items-center justify-between gap-2">
              <h2 class="text-base font-bold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="book-open" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'admin.coursesTitle' | t }}
              </h2>
              <ll-badge tone="success">{{ publishedCourses() }} / {{ totalCourses() }}</ll-badge>
            </div>
            <p class="text-xs text-[var(--color-text-secondary)]">{{ 'admin.coursesCardSubtitle' | t }}</p>
            <div class="flex flex-wrap items-center gap-3 text-xs font-semibold">
              <a routerLink="/admin/courses" class="text-[var(--color-primary)] hover:underline">
                {{ 'nav.adminCourses' | t }} →
              </a>
              <a
                routerLink="/admin/courses"
                [queryParams]="{ tab: 'qa' }"
                class="text-[var(--color-text-secondary)] hover:text-[var(--color-primary)]"
              >
                {{ 'controls.qa' | t }}
              </a>
              <a
                routerLink="/admin/courses"
                [queryParams]="{ tab: 'import' }"
                class="text-[var(--color-text-secondary)] hover:text-[var(--color-primary)]"
              >
                {{ 'controls.import' | t }}
              </a>
            </div>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-3">
            <div class="flex items-center justify-between gap-2">
              <h2 class="text-base font-bold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="bot" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'nav.adminAi' | t }}
              </h2>
              @if (aiAgents().length > 0) {
                <ll-badge tone="primary">{{ enabledAgentsCount() }} / {{ aiAgents().length }}</ll-badge>
              }
            </div>
            <p class="text-xs text-[var(--color-text-secondary)]">{{ 'admin.aiOpsSubtitle' | t }}</p>
            <div class="flex flex-wrap items-center gap-3 text-xs font-semibold">
              <a
                routerLink="/admin/ai"
                [queryParams]="{ tab: 'models' }"
                class="text-[var(--color-primary)] hover:underline"
              >
                {{ 'admin.settingsTabAi' | t }} →
              </a>
              <a
                routerLink="/admin/ai"
                [queryParams]="{ tab: 'agents' }"
                class="text-[var(--color-text-secondary)] hover:text-[var(--color-primary)]"
              >
                {{ 'controls.agents' | t }}
              </a>
              <a
                routerLink="/admin/ai"
                [queryParams]="{ tab: 'playground' }"
                class="text-[var(--color-text-secondary)] hover:text-[var(--color-primary)]"
              >
                {{ 'admin.aiPlaygroundTitle' | t }}
              </a>
            </div>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-3">
            <div class="flex items-center justify-between gap-2">
              <h2 class="text-base font-bold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="settings" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'nav.adminSettings' | t }}
              </h2>
              @if (aiRuntime(); as rt) {
                <ll-badge tone="sky">{{ rt.activeProvider }}</ll-badge>
              }
            </div>
            <p class="text-xs text-[var(--color-text-secondary)]">{{ 'admin.settingsHubSubtitle' | t }}</p>
            <div class="flex flex-wrap items-center gap-3 text-xs font-semibold">
              <a routerLink="/admin/settings" class="text-[var(--color-primary)] hover:underline">
                {{ 'admin.settingsTabConfig' | t }} →
              </a>
              <a
                routerLink="/admin/settings"
                [queryParams]="{ tab: 'integrations' }"
                class="text-[var(--color-text-secondary)] hover:text-[var(--color-primary)]"
              >
                {{ 'admin.settingsTabIntegrations' | t }}
              </a>
              <a
                routerLink="/admin/settings"
                [queryParams]="{ tab: 'billing' }"
                class="text-[var(--color-text-secondary)] hover:text-[var(--color-primary)]"
              >
                {{ 'admin.settingsTabBilling' | t }}
              </a>
              <a
                routerLink="/admin/settings"
                [queryParams]="{ tab: 'security' }"
                class="text-[var(--color-text-secondary)] hover:text-[var(--color-primary)]"
              >
                {{ 'admin.settingsTabSecurity' | t }}
              </a>
            </div>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-bold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="users" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'admin.usersTitle' | t }}
            </h2>
            <p class="text-xs text-[var(--color-text-secondary)]">{{ 'admin.rolesSubtitle' | t }}</p>
            <div class="flex items-center gap-3 text-xs font-semibold">
              <a routerLink="/admin/users" class="text-[var(--color-primary)] hover:underline">
                {{ 'nav.adminUsers' | t }} →
              </a>
              <a
                routerLink="/admin/users"
                [queryParams]="{ tab: 'roles' }"
                class="text-[var(--color-text-secondary)] hover:text-[var(--color-primary)]"
              >
                {{ 'nav.adminRoles' | t }}
              </a>
            </div>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-bold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="trending-up" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'nav.adminAnalytics' | t }}
            </h2>
            <p class="text-xs text-[var(--color-text-secondary)]">{{ 'admin.analyticsSubtitle' | t }}</p>
            <a routerLink="/admin/analytics" class="inline-flex text-xs font-semibold text-[var(--color-primary)] hover:underline">
              {{ 'nav.adminAnalytics' | t }} →
            </a>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-bold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="activity" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'nav.adminSystemOps' | t }}
            </h2>
            <p class="text-xs text-[var(--color-text-secondary)]">{{ 'm4.systemOpsSubtitle' | t }}</p>
            <a routerLink="/admin/system" class="inline-flex text-xs font-semibold text-[var(--color-primary)] hover:underline">
              {{ 'admin.settingsOpenSystemOps' | t }} →
            </a>
          </div>
        </ll-card>
      </div>
    </section>
  `,
})
export class AdminOverviewPage {
  private readonly analyticsApi = inject(AdminAnalyticsApiService);
  private readonly coursesApi = inject(AdminCoursesApiService);
  private readonly systemOpsApi = inject(SystemOperationsApiService);
  private readonly aiApi = inject(AdminAiApiService);
  protected readonly languages = inject(LanguageRegistryStore);

  protected readonly healthTones = DEPENDENCY_HEALTH_TONES;

  private readonly analyticsResource = rxResource({
    stream: () => this.analyticsApi.getOverview('30d', 'all'),
  });
  private readonly coursesResource = rxResource({
    stream: () =>
      this.coursesApi.queryCourses({
        search: null,
        targetLanguage: null,
        levelCode: null,
        status: null,
        page: 1,
        pageSize: 1,
      }),
  });
  private readonly publishedCoursesResource = rxResource({
    stream: () =>
      this.coursesApi.queryCourses({
        search: null,
        targetLanguage: null,
        levelCode: null,
        status: 'Published',
        page: 1,
        pageSize: 1,
      }),
  });
  private readonly healthResource = rxResource({
    stream: () => this.systemOpsApi.getSystemHealth(),
  });
  private readonly aiRuntimeResource = rxResource({
    stream: () => this.aiApi.getRuntimeConfig(),
  });
  private readonly aiAgentsResource = rxResource({
    stream: () => this.aiApi.listAgents(),
  });

  protected readonly analytics = computed(() =>
    this.analyticsResource.hasValue() ? this.analyticsResource.value() : null,
  );
  protected readonly health = computed(() =>
    this.healthResource.hasValue() ? this.healthResource.value() : null,
  );
  protected readonly primaryDependencies = computed(() =>
    (this.health()?.dependencies ?? []).slice(0, 4),
  );
  protected readonly aiRuntime = computed(() =>
    this.aiRuntimeResource.hasValue() ? this.aiRuntimeResource.value() : null,
  );
  protected readonly aiAgents = computed(() =>
    this.aiAgentsResource.hasValue() ? this.aiAgentsResource.value() : [],
  );
  protected readonly enabledAgentsCount = computed(
    () => this.aiAgents().filter((a) => a.isEnabled).length,
  );
  protected readonly totalUsers = computed(
    () => this.analytics()?.kpis.find((k) => k.key === 'totalUsers')?.value ?? 0,
  );
  protected readonly completedPractice = computed(
    () => this.analytics()?.kpis.find((k) => k.key === 'completedPractice')?.value ?? 0,
  );
  protected readonly totalCourses = computed(() =>
    this.coursesResource.hasValue() ? this.coursesResource.value().totalCount : 0,
  );
  protected readonly publishedCourses = computed(() =>
    this.publishedCoursesResource.hasValue() ? this.publishedCoursesResource.value().totalCount : 0,
  );
  protected readonly recentSeries = computed(() => {
    const all = this.analytics()?.dailySeries ?? [];
    return all.length > 14 ? all.slice(all.length - 14) : all;
  });

  protected readonly statusLabelKey = dependencyStatusLabelKey;

  protected reloadAll(): void {
    this.analyticsResource.reload();
    this.coursesResource.reload();
    this.publishedCoursesResource.reload();
    this.healthResource.reload();
    this.aiRuntimeResource.reload();
    this.aiAgentsResource.reload();
  }

  protected barHeight(value: number): number {
    const maxVal = Math.max(
      1,
      ...this.recentSeries().map((p) => p.activeLearners + p.registrations + p.completedPractice),
    );
    return Math.max(6, Math.round((value / maxVal) * 100));
  }
}
