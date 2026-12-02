import { Component, computed, inject, resource } from '@angular/core';
import { RouterLink, Routes } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../core/languages/language-registry.store';
import { AdminCourseEditorPage } from '../../features/admin/courses/admin-course-editor-page';
import { AdminCoursesApiService } from '../../features/admin/courses/admin-courses-api.service';
import { AdminCoursesPage } from '../../features/admin/courses/admin-courses-page';
import { AdminLessonPreviewPage } from '../../features/admin/courses/admin-lesson-preview-page';
import { AdminExercisesPage } from '../../features/admin/exercises/admin-exercises-page';
import { AdminUsersApiService } from '../../features/admin/users/admin-users-api.service';
import { AdminUsersPage } from '../../features/admin/users/admin-users-page';
import { ComingSoonPage, ComingSoonRouteData, UiCard, UiStatCard } from '../../shared/ui';
import { AdminShell } from './admin-shell';

@Component({
  selector: 'll-admin-overview-page',
  imports: [RouterLink, TranslatePipe, UiCard, UiStatCard],
  template: `
    <section class="space-y-6">
      <header class="flex flex-wrap items-center justify-between gap-4">
        <div class="flex items-center gap-3.5">
          <span class="inline-flex h-11 w-11 items-center justify-center rounded-2xl bg-[var(--color-primary-soft)] text-[var(--color-primary)]">
            <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
              <path d="M3 9l9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z" />
              <polyline points="9 22 9 12 15 12 15 22" />
            </svg>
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
        <a
          routerLink="/admin/courses"
          class="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] px-4 py-2.5 text-sm font-semibold text-white shadow-sm hover:opacity-95"
        >
          + {{ 'admin.newCourse' | t }}
        </a>
      </header>

      <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <ll-stat-card [value]="totalUsers()" [label]="'nav.adminUsers' | t" tone="primary">
          <svg statIcon width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" />
            <circle cx="9" cy="7" r="4" />
          </svg>
        </ll-stat-card>

        <ll-stat-card [value]="totalCourses()" [label]="'nav.adminCourses' | t" tone="sky">
          <svg statIcon width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20" />
            <path d="M6.5 2H20v20H6.5A2.5 2.5 0 0 1 4 19.5v-15A2.5 2.5 0 0 1 6.5 2z" />
          </svg>
        </ll-stat-card>

        <ll-stat-card [value]="publishedCourses()" [label]="'admin.statusPublished' | t" tone="success">
          <svg statIcon width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <polyline points="20 6 9 17 4 12" />
          </svg>
        </ll-stat-card>

        <ll-stat-card [value]="languages.languages().length || 1" [label]="'admin.courseTargetLanguage' | t" tone="warm">
          <svg statIcon width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <circle cx="12" cy="12" r="10" />
            <line x1="2" y1="12" x2="22" y2="12" />
          </svg>
        </ll-stat-card>
      </div>

      <!-- Visual Analytics Row (Area Growth Chart + CEFR Donut Chart) -->
      <div class="grid gap-5 lg:grid-cols-12">
        <div class="lg:col-span-7">
          <ll-card>
            <div class="space-y-4">
              <div class="flex items-center justify-between">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                  {{ 'admin.userGrowthTitle' | t }}
                </h2>
                <span class="text-xs font-semibold text-[var(--color-success)]">+12.8%</span>
              </div>

              <svg viewBox="0 0 420 140" class="w-full h-36" role="img" [attr.aria-label]="'admin.userGrowthTitle' | t">
                <defs>
                  <linearGradient id="ll-growth-fill" x1="0" y1="0" x2="0" y2="1">
                    <stop offset="0%" stop-color="#5B4FE9" stop-opacity="0.3" />
                    <stop offset="100%" stop-color="#5B4FE9" stop-opacity="0.02" />
                  </linearGradient>
                </defs>
                <path
                  d="M0 112 L60 95 L120 102 L180 76 L240 82 L300 54 L360 40 L420 20 L420 140 L0 140 Z"
                  fill="url(#ll-growth-fill)"
                />
                <path
                  d="M0 112 L60 95 L120 102 L180 76 L240 82 L300 54 L360 40 L420 20"
                  fill="none"
                  stroke="#5B4FE9"
                  stroke-width="3"
                  stroke-linecap="round"
                  stroke-linejoin="round"
                />
              </svg>
            </div>
          </ll-card>
        </div>

        <div class="lg:col-span-5">
          <ll-card>
            <div class="space-y-4">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                {{ 'admin.levelDistTitle' | t }}
              </h2>

              <div class="flex items-center gap-6">
                <svg viewBox="0 0 36 36" class="h-32 w-32 shrink-0 -rotate-90" aria-hidden="true">
                  <circle cx="18" cy="18" r="14" fill="none" stroke="#5B4FE9" stroke-width="5" stroke-dasharray="28 88" />
                  <circle cx="18" cy="18" r="14" fill="none" stroke="#22C55E" stroke-width="5" stroke-dasharray="22 88" stroke-dashoffset="-28" />
                  <circle cx="18" cy="18" r="14" fill="none" stroke="#F59E0B" stroke-width="5" stroke-dasharray="20 88" stroke-dashoffset="-50" />
                  <circle cx="18" cy="18" r="14" fill="none" stroke="#38BDF8" stroke-width="5" stroke-dasharray="18 88" stroke-dashoffset="-70" />
                </svg>

                <ul class="space-y-2 text-xs font-semibold flex-1">
                  <li class="flex items-center justify-between">
                    <span class="flex items-center gap-2"><span class="h-2.5 w-2.5 rounded-full bg-[#5B4FE9]"></span>A1</span>
                    <span class="text-[var(--color-text-secondary)]">32%</span>
                  </li>
                  <li class="flex items-center justify-between">
                    <span class="flex items-center gap-2"><span class="h-2.5 w-2.5 rounded-full bg-[#22C55E]"></span>A2</span>
                    <span class="text-[var(--color-text-secondary)]">25%</span>
                  </li>
                  <li class="flex items-center justify-between">
                    <span class="flex items-center gap-2"><span class="h-2.5 w-2.5 rounded-full bg-[#F59E0B]"></span>B1</span>
                    <span class="text-[var(--color-text-secondary)]">23%</span>
                  </li>
                  <li class="flex items-center justify-between">
                    <span class="flex items-center gap-2"><span class="h-2.5 w-2.5 rounded-full bg-[#38BDF8]"></span>B2–C2</span>
                    <span class="text-[var(--color-text-secondary)]">20%</span>
                  </li>
                </ul>
              </div>
            </div>
          </ll-card>
        </div>
      </div>

      <div class="grid gap-4 md:grid-cols-2">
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
      </div>
    </section>
  `,
})
class AdminOverviewPage {
  private readonly usersApi = inject(AdminUsersApiService);
  private readonly coursesApi = inject(AdminCoursesApiService);
  protected readonly languages = inject(LanguageRegistryStore);

  private readonly usersStats = resource({
    loader: () =>
      firstValueFrom(this.usersApi.queryUsers({ search: null, status: null, page: 1, pageSize: 1 })),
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

  protected readonly totalUsers = computed(() => this.usersStats.value()?.totalCount ?? 0);
  protected readonly totalCourses = computed(() => this.coursesStats.value()?.totalCount ?? 0);
  protected readonly publishedCourses = computed(
    () => (this.coursesStats.value()?.items ?? []).filter((c) => c.status === 'Published').length,
  );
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
        path: APP_ROUTES.users,
        component: AdminUsersPage,
      },
      {
        path: 'roles',
        component: ComingSoonPage,
        data: {
          titleKey: 'nav.adminRoles',
          subtitleKey: 'placeholder.adminRolesDesc',
          icon: '🛡️',
          ctaRoute: '/admin/users',
          ctaLabelKey: 'nav.adminUsers',
        } satisfies ComingSoonRouteData,
      },
      {
        path: 'ai',
        component: ComingSoonPage,
        data: {
          titleKey: 'nav.adminAi',
          subtitleKey: 'placeholder.adminAiDesc',
          icon: '🤖',
          ctaRoute: '/admin/courses',
          ctaLabelKey: 'nav.adminCourses',
        } satisfies ComingSoonRouteData,
      },
      {
        path: 'analytics',
        component: ComingSoonPage,
        data: {
          titleKey: 'nav.adminAnalytics',
          subtitleKey: 'placeholder.adminAnalyticsDesc',
          icon: '📈',
          ctaRoute: '/admin',
          ctaLabelKey: 'nav.adminOverview',
        } satisfies ComingSoonRouteData,
      },
      {
        path: 'settings',
        component: ComingSoonPage,
        data: {
          titleKey: 'nav.adminSettings',
          subtitleKey: 'placeholder.adminSettingsDesc',
          icon: '⚙️',
          ctaRoute: '/admin',
          ctaLabelKey: 'nav.adminOverview',
        } satisfies ComingSoonRouteData,
      },
    ],
  },
];
