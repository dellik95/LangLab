import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { entitlementGuard } from '../../core/guards/auth.guards';
import { ENTITLEMENT_KEYS } from '../../core/session/session.store';
import { StudentShell } from './student-shell';

export const STUDENT_ROUTES: Routes = [
  {
    path: APP_ROUTES.root,
    component: StudentShell,
    children: [
      {
        path: APP_ROUTES.root,
        loadComponent: () =>
          import('../../features/dashboard/student-dashboard-page').then(
            (m) => m.StudentDashboardPage,
          ),
      },
      {
        path: APP_ROUTES.courses,
        loadComponent: () =>
          import('../../features/catalog/catalog-page').then((m) => m.CatalogPage),
      },
      {
        path: `${APP_ROUTES.courses}/:slug`,
        loadComponent: () =>
          import('../../features/catalog/course-detail-page').then((m) => m.CourseDetailPage),
      },
      {
        path: APP_ROUTES.onboarding,
        loadComponent: () =>
          import('../../features/onboarding/onboarding-page').then((m) => m.OnboardingPage),
      },
      {
        path: APP_ROUTES.profile,
        loadComponent: () =>
          import('../../features/profile/profile-page').then((m) => m.ProfilePage),
      },
      {
        path: 'lessons/:id',
        loadComponent: () =>
          import('../../features/lesson-player/lesson-player-page').then((m) => m.LessonPlayerPage),
      },
      {
        path: APP_ROUTES.learningPath,
        loadComponent: () =>
          import('../../features/learning-path/learning-path-page').then((m) => m.LearningPathPage),
      },
      {
        path: APP_ROUTES.practice,
        loadComponent: () =>
          import('../../features/practice/practice-center-page').then((m) => m.PracticeCenterPage),
      },
      {
        path: `${APP_ROUTES.practice}/mistakes`,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.practiceUnlimited)],
        loadComponent: () =>
          import('../../features/practice/mistakes/mistakes-review-page').then(
            (m) => m.MistakesReviewPage,
          ),
      },
      {
        path: `${APP_ROUTES.practice}/session/:id`,
        loadComponent: () =>
          import('../../features/practice/practice-session-page').then(
            (m) => m.PracticeSessionPage,
          ),
      },
      {
        path: `${APP_ROUTES.practice}/results/:id`,
        loadComponent: () =>
          import('../../features/practice/practice-results-page').then(
            (m) => m.PracticeResultsPage,
          ),
      },
      {
        path: APP_ROUTES.aiTutor,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiTutor)],
        loadComponent: () =>
          import('../../features/ai/tutor/ai-tutor-page').then((m) => m.AiTutorPage),
      },
      {
        path: APP_ROUTES.aiTranslator,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiTranslator)],
        loadComponent: () =>
          import('../../features/ai/ai-translator-page').then((m) => m.AiTranslatorPage),
      },
      {
        path: APP_ROUTES.aiGenerator,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiExerciseGenerator)],
        loadComponent: () =>
          import('../../features/ai/exercise-generator/ai-exercise-generator-page').then(
            (m) => m.AiExerciseGeneratorPage,
          ),
      },
      {
        path: APP_ROUTES.aiRoleplay,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiRoleplay)],
        loadComponent: () =>
          import('../../features/ai/roleplay/ai-roleplay-page').then((m) => m.AiRoleplayPage),
      },
      {
        path: APP_ROUTES.aiWriting,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiWritingReview)],
        loadComponent: () =>
          import('../../features/ai/writing/ai-writing-page').then((m) => m.AiWritingPage),
      },
      {
        path: APP_ROUTES.aiStudyPlan,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiTutor)],
        loadComponent: () =>
          import('../../features/ai/study-plan/ai-study-plan-page').then((m) => m.AiStudyPlanPage),
      },
      {
        path: APP_ROUTES.aiSpeaking,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiPronunciation)],
        loadComponent: () =>
          import('../../features/ai/speaking/ai-speaking-page').then((m) => m.AiSpeakingPage),
      },
      {
        path: APP_ROUTES.vocabulary,
        loadComponent: () =>
          import('../../features/vocabulary/vocabulary-page').then((m) => m.VocabularyPage),
      },
      {
        path: 'grammar',
        loadComponent: () =>
          import('../../features/grammar/grammar-page').then((m) => m.GrammarPage),
      },
      {
        path: APP_ROUTES.progress,
        loadComponent: () =>
          import('../../features/progress/progress-page').then((m) => m.ProgressPage),
      },
      {
        path: 'achievements',
        loadComponent: () =>
          import('../../features/achievements/achievements-page').then((m) => m.AchievementsPage),
      },
      {
        path: 'teams',
        loadComponent: () =>
          import('../../features/teams/teams-page').then((m) => m.TeamsPage),
      },
      {
        path: 'community',
        loadComponent: () =>
          import('../../features/community/community-leaderboard-page').then(
            (m) => m.CommunityLeaderboardPage,
          ),
      },
      {
        path: 'offline',
        redirectTo: APP_ROUTES.courses,
        pathMatch: 'full',
      },
    ],
  },
];
