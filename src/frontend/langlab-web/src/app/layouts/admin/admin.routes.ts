import { Component } from '@angular/core';
import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { AdminCourseEditorPage } from '../../features/admin/courses/admin-course-editor-page';
import { AdminCoursesPage } from '../../features/admin/courses/admin-courses-page';
import { AdminLessonPreviewPage } from '../../features/admin/courses/admin-lesson-preview-page';
import { AdminUsersPage } from '../../features/admin/users/admin-users-page';
import { UiCard } from '../../shared/ui';
import { AdminShell } from './admin-shell';

@Component({
  selector: 'll-admin-overview-page',
  imports: [TranslatePipe, UiCard],
  template: `
    <section class="space-y-4">
      <h1 class="text-2xl font-bold">{{ 'admin.overviewTitle' | t }}</h1>
      <ll-card>
        <p class="text-sm text-[var(--color-text-secondary)]">
          {{ 'admin.overviewSubtitle' | t }}
        </p>
      </ll-card>
    </section>
  `,
})
class AdminOverviewPage {}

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
