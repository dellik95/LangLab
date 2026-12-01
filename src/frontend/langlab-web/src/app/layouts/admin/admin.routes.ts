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
import { AdminUsersApiService } from '../../features/admin/users/admin-users-api.service';
import { AdminUsersPage } from '../../features/admin/users/admin-users-page';
import { UiBadge, UiCard } from '../../shared/ui';
import { AdminShell } from './admin-shell';

@Component({
  selector: 'll-admin-overview-page',
  imports: [RouterLink, TranslatePipe, UiBadge, UiCard],
  template: `
    <section class="space-y-6">
      <header class="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 class="text-2xl sm:text-3xl font-extrabold tracking-tight text-[var(--color-text-primary)]">
            {{ 'admin.overviewTitle' | t }}
          </h1>
          <p class="text-sm text-[var(--color-text-secondary)] mt-1">
            {{ 'admin.overviewSubtitle' | t }}
          </p>
        </div>
        <a
          routerLink="/admin/courses"
          class="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] px-4 py-2.5 text-sm font-semibold text-white shadow-sm hover:opacity-95"
        >
          + {{ 'admin.newCourse' | t }}
        </a>
      </header>

      <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <ll-card>
          <div class="text-2xl font-extrabold text-[var(--color-text-primary)]">{{ totalUsers() }}</div>
          <div class="text-xs text-[var(--color-text-secondary)] mt-1">{{ 'nav.adminUsers' | t }}</div>
        </ll-card>

        <ll-card>
          <div class="text-2xl font-extrabold text-[var(--color-text-primary)]">{{ totalCourses() }}</div>
          <div class="text-xs text-[var(--color-text-secondary)] mt-1">{{ 'nav.adminCourses' | t }}</div>
        </ll-card>

        <ll-card>
          <div class="text-2xl font-extrabold text-[var(--color-success)]">{{ publishedCourses() }}</div>
          <div class="text-xs text-[var(--color-text-secondary)] mt-1">{{ 'admin.statusPublished' | t }}</div>
        </ll-card>

        <ll-card>
          <div class="flex items-center gap-2">
            <span class="text-2xl font-extrabold text-[var(--color-text-primary)]">
              {{ languages.languages().length || 1 }}
            </span>
            <ll-badge tone="warm">ES</ll-badge>
          </div>
          <div class="text-xs text-[var(--color-text-secondary)] mt-1">{{ 'admin.courseTargetLanguage' | t }}</div>
        </ll-card>
      </div>

      <div class="grid gap-4 md:grid-cols-2">
        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-bold">{{ 'admin.coursesTitle' | t }}</h2>
            <p class="text-sm text-[var(--color-text-secondary)]">{{ 'catalog.subtitle' | t }}</p>
            <a routerLink="/admin/courses" class="inline-flex text-sm font-semibold text-[var(--color-primary)] hover:underline">
              {{ 'nav.adminCourses' | t }} →
            </a>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-bold">{{ 'admin.usersTitle' | t }}</h2>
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
        path: APP_ROUTES.users,
        component: AdminUsersPage,
      },
    ],
  },
];
