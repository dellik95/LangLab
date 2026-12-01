import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { CatalogPage } from '../../features/catalog/catalog-page';
import { CourseDetailPage } from '../../features/catalog/course-detail-page';
import { StudentDashboardPage } from '../../features/dashboard/student-dashboard-page';
import { LessonPlayerPage } from '../../features/lesson-player/lesson-player-page';
import { OnboardingPage } from '../../features/onboarding/onboarding-page';
import { PracticeCenterPage } from '../../features/practice/practice-center-page';
import { PracticeResultsPage } from '../../features/practice/practice-results-page';
import { PracticeSessionPage } from '../../features/practice/practice-session-page';
import { ProfilePage } from '../../features/profile/profile-page';
import { ProgressPage } from '../../features/progress/progress-page';
import { ComingSoonPage, ComingSoonRouteData } from '../../shared/ui';
import { StudentShell } from './student-shell';

export const STUDENT_ROUTES: Routes = [
  {
    path: APP_ROUTES.root,
    component: StudentShell,
    children: [
      {
        path: APP_ROUTES.root,
        component: StudentDashboardPage,
      },
      {
        path: APP_ROUTES.courses,
        component: CatalogPage,
      },
      {
        path: `${APP_ROUTES.courses}/:slug`,
        component: CourseDetailPage,
      },
      {
        path: APP_ROUTES.onboarding,
        component: OnboardingPage,
      },
      {
        path: APP_ROUTES.profile,
        component: ProfilePage,
      },
      {
        path: 'lessons/:id',
        component: LessonPlayerPage,
      },
      {
        path: 'learning-path',
        component: ComingSoonPage,
        data: {
          titleKey: 'nav.learningPath',
          subtitleKey: 'placeholder.learningPathDesc',
          icon: '🗺️',
          ctaRoute: '/app/courses',
          ctaLabelKey: 'nav.courses',
        } satisfies ComingSoonRouteData,
      },
      {
        path: APP_ROUTES.practice,
        component: PracticeCenterPage,
      },
      {
        path: `${APP_ROUTES.practice}/session/:id`,
        component: PracticeSessionPage,
      },
      {
        path: `${APP_ROUTES.practice}/results/:id`,
        component: PracticeResultsPage,
      },
      {
        path: 'ai-tutor',
        component: ComingSoonPage,
        data: {
          titleKey: 'nav.aiTutor',
          subtitleKey: 'placeholder.aiTutorDesc',
          icon: '🤖',
          ctaRoute: '/app/courses',
          ctaLabelKey: 'nav.courses',
        } satisfies ComingSoonRouteData,
      },
      {
        path: 'vocabulary',
        component: ComingSoonPage,
        data: {
          titleKey: 'nav.vocabulary',
          subtitleKey: 'placeholder.vocabularyDesc',
          icon: '📚',
          ctaRoute: '/app/courses',
          ctaLabelKey: 'nav.courses',
        } satisfies ComingSoonRouteData,
      },
      {
        path: 'grammar',
        component: ComingSoonPage,
        data: {
          titleKey: 'nav.grammar',
          subtitleKey: 'placeholder.grammarDesc',
          icon: '📘',
          ctaRoute: '/app/courses',
          ctaLabelKey: 'nav.courses',
        } satisfies ComingSoonRouteData,
      },
      {
        path: APP_ROUTES.progress,
        component: ProgressPage,
      },
      {
        path: 'achievements',
        component: ComingSoonPage,
        data: {
          titleKey: 'nav.achievements',
          subtitleKey: 'placeholder.achievementsDesc',
          icon: '🏆',
          ctaRoute: '/app/courses',
          ctaLabelKey: 'nav.courses',
        } satisfies ComingSoonRouteData,
      },
    ],
  },
];
