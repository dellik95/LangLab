import { Component, computed, inject, resource } from '@angular/core';
import { RouterLink, Routes } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../core/languages/language-registry.store';
import { AdminAnalyticsApiService } from '../../features/admin/analytics/admin-analytics-api.service';
import { AdminAnalyticsPage } from '../../features/admin/analytics/admin-analytics-page';
import { AdminAiPage } from '../../features/admin/ai/admin-ai-page';
import { AdminContentOpsPage } from '../../features/admin/content-ops/admin-content-ops-page';
import { AdminAiCourseStudioPage } from '../../features/admin/courses/admin-ai-course-studio-page';
import { AdminCourseEditorPage } from '../../features/admin/courses/admin-course-editor-page';
import { AdminCoursesApiService } from '../../features/admin/courses/admin-courses-api.service';
import { AdminCoursesPage } from '../../features/admin/courses/admin-courses-page';
import { AdminLessonPreviewPage } from '../../features/admin/courses/admin-lesson-preview-page';
import { AdminExercisesPage } from '../../features/admin/exercises/admin-exercises-page';
import { AdminMediaLibraryPage } from '../../features/admin/media/admin-media-library-page';
import { AdminRolesPage } from '../../features/admin/roles/admin-roles-page';
import { AdminSettingsPage } from '../../features/admin/settings/admin-settings-page';
import { AdminSystemOpsPage } from '../../features/admin/system-ops/admin-system-ops-page';
import { AdminUserDetailPage } from '../../features/admin/users/admin-user-detail-page';
import { AdminUsersPage } from '../../features/admin/users/admin-users-page';
import { UiBadge, UiCard, UiIcon, UiStatCard } from '../../shared/ui';
import { AdminShell } from './admin-shell';

@Component({
  selector: 'll-admin-overview-page',
  imports: [RouterLink, TranslatePipe, UiBadge, UiCard, UiIcon, UiStatCard],
  template: `
    <section class="space-y-6">
      <header class="flex flex-wrap items-center justify-between gap-4">
        <div class="flex items-center gap-3.5">
          <span class="inline-flex h-11 w-11 items-center justify-center rounded-2xl bg-[var(--color-primary-soft)] text-[var(--color-primary)]">
            <ll-icon name="home" [size]="22" />
          </span>
          <div>
            <h1 class="text-2xl sm:text-3xl font-extrabold tracking-tight text-[var(--color-text-primary)]">
              {{ 'admin.overviewTitle' | t }}
            </h1>
            <p class="text-sm text-[var(--color-text-secondary)]">
              {{ 'admin.overviewSubtitle' | t }}
            </p>
          </div>
        </div>
        <div class="flex items-center gap-2.5">
          <a
            routerLink="/admin/analytics"
            class="inline-flex items-center gap-2 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-4 py-2.5 text-sm font-semibold text-[var(--color-text-primary)] hover:border-[var(--color-primary)]"
          >
            <ll-icon name="trending-up" [size]="16" />
            {{ 'nav.adminAnalytics' | t }}
          </a>
          <a
            routerLink="/admin/courses"
            class="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] px-4 py-2.5 text-sm font-semibold text-white shadow-sm hover:opacity-95"
          >
            <ll-icon name="plus" [size]="16" />
            {{ 'admin.newCourse' | t }}
          </a>
        </div>
      </header>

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

      <!-- Real Live Analytics Row (#44) -->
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
                      <span>CEFR {{ cohort.levelCode }}</span>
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

      <div class="grid gap-4 md:grid-cols-3">
        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-bold text-[var(--color-text-primary)]">{{ 'admin.coursesTitle' | t }}</h2>
            <p class="text-sm text-[var(--color-text-secondary)]">{{ 'catalog.subtitle' | t }}</p>
            <a routerLink="/admin/courses" class="inline-flex text-sm font-semibold text-[var(--color-primary)] hover:underline">
              {{ 'nav.adminCourses' | t }} →
            </a>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-bold text-[var(--color-text-primary)]">{{ 'admin.usersTitle' | t }}</h2>
            <p class="text-sm text-[var(--color-text-secondary)]">{{ 'admin.usersSearchPlaceholder' | t }}</p>
            <a routerLink="/admin/users" class="inline-flex text-sm font-semibold text-[var(--color-primary)] hover:underline">
              {{ 'nav.adminUsers' | t }} →
            </a>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-bold text-[var(--color-text-primary)]">{{ 'nav.adminRoles' | t }}</h2>
            <p class="text-sm text-[var(--color-text-secondary)]">{{ 'admin.rolesSubtitle' | t }}</p>
            <a routerLink="/admin/roles" class="inline-flex text-sm font-semibold text-[var(--color-primary)] hover:underline">
              {{ 'nav.adminRoles' | t }} →
            </a>
          </div>
        </ll-card>
      </div>
    </section>
  `,
})
class AdminOverviewPage {
  private readonly analyticsApi = inject(AdminAnalyticsApiService);
  private readonly coursesApi = inject(AdminCoursesApiService);
  protected readonly languages = inject(LanguageRegistryStore);

  private readonly analyticsStats = resource({
    loader: () => firstValueFrom(this.analyticsApi.getOverview('30d', 'all')),
  });

  private readonly coursesStats = resource({
    loader: () =>
      firstValueFrom(
        this.coursesApi.queryCourses({
          search: null,
          targetLanguage: null,
          levelCode: null,
          status: null,
          page: 1,
          pageSize: 50,
        }),
      ),
  });

  protected readonly analytics = computed(() => this.analyticsStats.value() ?? null);
  protected readonly totalUsers = computed(
    () => this.analytics()?.kpis.find((k) => k.key === 'totalUsers')?.value ?? 0,
  );
  protected readonly completedPractice = computed(
    () => this.analytics()?.kpis.find((k) => k.key === 'completedPractice')?.value ?? 0,
  );
  protected readonly totalCourses = computed(() => this.coursesStats.value()?.totalCount ?? 0);
  protected readonly publishedCourses = computed(
    () => (this.coursesStats.value()?.items ?? []).filter((c) => c.status === 'Published').length,
  );
  protected readonly recentSeries = computed(() => {
    const all = this.analytics()?.dailySeries ?? [];
    return all.length > 14 ? all.slice(all.length - 14) : all;
  });

  protected barHeight(value: number): number {
    const maxVal = Math.max(
      1,
      ...this.recentSeries().map((p) => p.activeLearners + p.registrations + p.completedPractice),
    );
    return Math.max(6, Math.round((value / maxVal) * 100));
  }
}

export const ADMIN_ROUTES: Routes = [
  {
    path: APP_ROUTES.root,
    component: AdminShell,
    children: [
      {
        path: APP_ROUTES.root,
        component: AdminOverviewPage,
      },
      {
        path: APP_ROUTES.courses,
        component: AdminCoursesPage,
      },
      {
        path: `${APP_ROUTES.courses}/ai-studio`,
        component: AdminAiCourseStudioPage,
      },
      {
        path: `${APP_ROUTES.courses}/:id`,
        component: AdminCourseEditorPage,
      },
      {
        path: 'lessons/:id/preview',
        component: AdminLessonPreviewPage,
      },
      {
        path: APP_ROUTES.exercises,
        component: AdminExercisesPage,
      },
      {
        path: 'media',
        component: AdminMediaLibraryPage,
      },
      {
        path: 'content-ops',
        component: AdminContentOpsPage,
      },
      {
        path: APP_ROUTES.users,
        component: AdminUsersPage,
      },
      {
        path: `${APP_ROUTES.users}/:id`,
        component: AdminUserDetailPage,
      },
      {
        path: 'roles',
        component: AdminRolesPage,
      },
      {
        path: 'ai',
        component: AdminAiPage,
      },
      {
        path: 'analytics',
        component: AdminAnalyticsPage,
      },
      {
        path: 'settings',
        component: AdminSettingsPage,
      },
      {
        path: 'system',
        component: AdminSystemOpsPage,
      },
    ],
  },
];
