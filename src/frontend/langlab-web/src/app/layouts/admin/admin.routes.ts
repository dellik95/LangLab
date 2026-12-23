import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { AdminShell } from './admin-shell';

export const ADMIN_ROUTES: Routes = [
  {
    path: APP_ROUTES.root,
    component: AdminShell,
    children: [
      {
        path: APP_ROUTES.root,
        loadComponent: () =>
          import('../../features/admin/overview/admin-overview-page').then((m) => m.AdminOverviewPage),
      },
      {
        path: APP_ROUTES.courses,
        loadComponent: () =>
          import('../../features/admin/courses/admin-courses-page').then((m) => m.AdminCoursesPage),
      },
      {
        path: `${APP_ROUTES.courses}/ai-studio`,
        loadComponent: () =>
          import('../../features/admin/courses/admin-ai-course-studio-page').then(
            (m) => m.AdminAiCourseStudioPage,
          ),
      },
      {
        path: `${APP_ROUTES.courses}/:id`,
        canDeactivate: [
          (component: { confirmLeave?: () => Promise<boolean> | boolean }) =>
            component.confirmLeave ? component.confirmLeave() : true,
        ],
        loadComponent: () =>
          import('../../features/admin/courses/admin-course-editor-page').then(
            (m) => m.AdminCourseEditorPage,
          ),
      },
      {
        path: 'lessons/:id/preview',
        loadComponent: () =>
          import('../../features/admin/courses/admin-lesson-preview-page').then(
            (m) => m.AdminLessonPreviewPage,
          ),
      },
      {
        path: APP_ROUTES.exercises,
        loadComponent: () =>
          import('../../features/admin/exercises/admin-exercises-page').then(
            (m) => m.AdminExercisesPage,
          ),
      },
      {
        path: 'media',
        loadComponent: () =>
          import('../../features/admin/media/admin-media-library-page').then(
            (m) => m.AdminMediaLibraryPage,
          ),
      },
      {
        path: 'content-ops',
        loadComponent: () =>
          import('../../features/admin/content-ops/admin-content-ops-page').then(
            (m) => m.AdminContentOpsPage,
          ),
      },
      {
        path: APP_ROUTES.users,
        loadComponent: () =>
          import('../../features/admin/users/admin-users-page').then((m) => m.AdminUsersPage),
      },
      {
        path: `${APP_ROUTES.users}/:id`,
        loadComponent: () =>
          import('../../features/admin/users/admin-user-detail-page').then(
            (m) => m.AdminUserDetailPage,
          ),
      },
      {
        path: 'roles',
        loadComponent: () =>
          import('../../features/admin/roles/admin-roles-page').then((m) => m.AdminRolesPage),
      },
      {
        path: 'ai',
        loadComponent: () =>
          import('../../features/admin/ai/admin-ai-page').then((m) => m.AdminAiPage),
      },
      {
        path: 'analytics',
        loadComponent: () =>
          import('../../features/admin/analytics/admin-analytics-page').then(
            (m) => m.AdminAnalyticsPage,
          ),
      },
      {
        path: 'settings',
        loadComponent: () =>
          import('../../features/admin/settings/admin-settings-page').then(
            (m) => m.AdminSettingsPage,
          ),
      },
      {
        path: 'system',
        loadComponent: () =>
          import('../../features/admin/system-ops/admin-system-ops-page').then(
            (m) => m.AdminSystemOpsPage,
          ),
      },
    ],
  },
];
