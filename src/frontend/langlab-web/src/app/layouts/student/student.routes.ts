import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { entitlementGuard } from '../../core/guards/auth.guards';
import { ENTITLEMENT_KEYS } from '../../core/session/session.store';
import { AiTranslatorPage } from '../../features/ai/ai-translator-page';
import { AiExerciseGeneratorPage } from '../../features/ai/exercise-generator/ai-exercise-generator-page';
import { AiRoleplayPage } from '../../features/ai/roleplay/ai-roleplay-page';
import { AiTutorPage } from '../../features/ai/tutor/ai-tutor-page';
import { AiWritingPage } from '../../features/ai/writing/ai-writing-page';
import { CatalogPage } from '../../features/catalog/catalog-page';
import { CourseDetailPage } from '../../features/catalog/course-detail-page';
import { StudentDashboardPage } from '../../features/dashboard/student-dashboard-page';
import { LearningPathPage } from '../../features/learning-path/learning-path-page';
import { LessonPlayerPage } from '../../features/lesson-player/lesson-player-page';
import { OnboardingPage } from '../../features/onboarding/onboarding-page';
import { MistakesReviewPage } from '../../features/practice/mistakes/mistakes-review-page';
import { PracticeCenterPage } from '../../features/practice/practice-center-page';
import { PracticeResultsPage } from '../../features/practice/practice-results-page';
import { PracticeSessionPage } from '../../features/practice/practice-session-page';
import { ProfilePage } from '../../features/profile/profile-page';
import { ProgressPage } from '../../features/progress/progress-page';
import { VocabularyPage } from '../../features/vocabulary/vocabulary-page';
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
        path: APP_ROUTES.learningPath,
        component: LearningPathPage,
      },
      {
        path: APP_ROUTES.practice,
        component: PracticeCenterPage,
      },
      {
        path: `${APP_ROUTES.practice}/mistakes`,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.practiceUnlimited)],
        component: MistakesReviewPage,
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
        path: APP_ROUTES.aiTutor,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiTutor)],
        component: AiTutorPage,
      },
      {
        path: APP_ROUTES.aiTranslator,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiTranslator)],
        component: AiTranslatorPage,
      },
      {
        path: APP_ROUTES.aiGenerator,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiExerciseGenerator)],
        component: AiExerciseGeneratorPage,
      },
      {
        path: APP_ROUTES.aiRoleplay,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiRoleplay)],
        component: AiRoleplayPage,
      },
      {
        path: APP_ROUTES.aiWriting,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiWritingReview)],
        component: AiWritingPage,
      },
      {
        path: APP_ROUTES.vocabulary,
        component: VocabularyPage,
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
