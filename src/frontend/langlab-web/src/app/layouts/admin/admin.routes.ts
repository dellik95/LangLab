import { inject } from '@angular/core';
import { Router, type Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { AdminShell } from './admin-shell';

export const ADMIN_ROUTES: Routes = [
  {
    path: APP_ROUTES.root,
    component: AdminShell,
    children: [
      {
        path: APP_ROUTES.root,
        title: 'nav.adminOverview',
        loadComponent: () =>
          import('../../features/admin/overview/admin-overview-page').then((m) => m.AdminOverviewPage),
      },
      {
        path: APP_ROUTES.courses,
        title: 'nav.adminCourses',
        loadComponent: () =>
          import('../../features/admin/courses/admin-courses-page').then((m) => m.AdminCoursesPage),
      },
      {
        path: `${APP_ROUTES.courses}/ai-studio`,
        title: 'nav.adminAiCourseStudio',
        loadComponent: () =>
          import('../../features/admin/courses/admin-ai-course-studio-page').then(
            (m) => m.AdminAiCourseStudioPage,
          ),
      },
      {
        path: `${APP_ROUTES.courses}/:id`,
        title: 'nav.adminCourses',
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
        title: 'nav.adminCourses',
        loadComponent: () =>
          import('../../features/admin/courses/admin-lesson-preview-page').then(
            (m) => m.AdminLessonPreviewPage,
          ),
      },
      {
        path: APP_ROUTES.exercises,
        title: 'nav.adminExercises',
        loadComponent: () =>
          import('../../features/admin/exercises/admin-exercises-page').then(
            (m) => m.AdminExercisesPage,
          ),
      },
      {
        path: 'media',
        title: 'nav.adminMedia',
        loadComponent: () =>
          import('../../features/admin/media/admin-media-library-page').then(
            (m) => m.AdminMediaLibraryPage,
          ),
      },
      {
        path: 'content-ops',
        redirectTo: (route) => {
          const rawTab = route.queryParamMap.get('tab');
          const tab =
            rawTab && ['qa', 'taxonomy', 'import', 'export'].includes(rawTab) ? rawTab : 'qa';
          return inject(Router).createUrlTree(['/admin/courses'], { queryParams: { tab } });
        },
      },
      {
        path: APP_ROUTES.users,
        title: 'nav.adminUsers',
        loadComponent: () =>
          import('../../features/admin/users/admin-users-page').then((m) => m.AdminUsersPage),
      },
      {
        path: `${APP_ROUTES.users}/:id`,
        title: 'nav.adminUsers',
        loadComponent: () =>
          import('../../features/admin/users/admin-user-detail-page').then(
            (m) => m.AdminUserDetailPage,
          ),
      },
      {
        path: 'roles',
        redirectTo: () =>
          inject(Router).createUrlTree(['/admin/users'], { queryParams: { tab: 'roles' } }),
      },
      {
        path: 'ai',
        title: 'nav.adminAi',
        loadComponent: () =>
          import('../../features/admin/ai/admin-ai-page').then((m) => m.AdminAiPage),
      },
      {
        path: 'analytics',
        title: 'nav.adminAnalytics',
        loadComponent: () =>
          import('../../features/admin/analytics/admin-analytics-page').then(
            (m) => m.AdminAnalyticsPage,
          ),
      },
      {
        path: 'settings',
        title: 'nav.adminSettings',
        loadComponent: () =>
          import('../../features/admin/settings/admin-settings-page').then(
            (m) => m.AdminSettingsPage,
          ),
      },
      {
        path: 'system',
        title: 'nav.adminSystemOps',
        loadComponent: () =>
          import('../../features/admin/system-ops/admin-system-ops-page').then(
            (m) => m.AdminSystemOpsPage,
          ),
      },
    ],
  },
];
