import { inject } from '@angular/core';
import { Router, Routes } from '@angular/router';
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
        title: 'nav.dashboard',
        loadComponent: () =>
          import('../../features/dashboard/student-dashboard-page').then(
            (m) => m.StudentDashboardPage,
          ),
      },
      {
        path: APP_ROUTES.courses,
        title: 'nav.courses',
        loadComponent: () =>
          import('../../features/catalog/catalog-page').then((m) => m.CatalogPage),
      },
      {
        path: `${APP_ROUTES.courses}/:slug`,
        title: 'nav.courses',
        loadComponent: () =>
          import('../../features/catalog/course-detail-page').then((m) => m.CourseDetailPage),
      },
      {
        path: APP_ROUTES.onboarding,
        title: 'onboarding.title',
        loadComponent: () =>
          import('../../features/onboarding/onboarding-page').then((m) => m.OnboardingPage),
      },
      {
        path: APP_ROUTES.profile,
        title: 'nav.profile',
        loadComponent: () =>
          import('../../features/profile/profile-page').then((m) => m.ProfilePage),
      },
      {
        path: 'lessons/:id',
        title: 'nav.courses',
        loadComponent: () =>
          import('../../features/lesson-player/lesson-player-page').then((m) => m.LessonPlayerPage),
      },
      {
        path: APP_ROUTES.learningPath,
        title: 'nav.learningPath',
        loadComponent: () =>
          import('../../features/learning-path/learning-path-page').then((m) => m.LearningPathPage),
      },
      {
        path: APP_ROUTES.practice,
        title: 'nav.practice',
        loadComponent: () =>
          import('../../features/practice/practice-center-page').then((m) => m.PracticeCenterPage),
      },
      {
        path: `${APP_ROUTES.practice}/mistakes`,
        title: 'ux.mistakesPageTitle',
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.practiceUnlimited)],
        loadComponent: () =>
          import('../../features/practice/mistakes/mistakes-review-page').then(
            (m) => m.MistakesReviewPage,
          ),
      },
      {
        path: `${APP_ROUTES.practice}/session/:id`,
        title: 'nav.practice',
        loadComponent: () =>
          import('../../features/practice/practice-session-page').then(
            (m) => m.PracticeSessionPage,
          ),
      },
      {
        path: `${APP_ROUTES.practice}/results/:id`,
        title: 'nav.practice',
        loadComponent: () =>
          import('../../features/practice/practice-results-page').then(
            (m) => m.PracticeResultsPage,
          ),
      },
      {
        path: APP_ROUTES.aiTutor,
        title: 'ai.tutorTitle',
        loadComponent: () =>
          import('../../features/ai/tutor/ai-tutor-page').then((m) => m.AiTutorPage),
      },
      {
        path: APP_ROUTES.aiTranslator,
        title: 'ai.plainTranslatorTitle',
        loadComponent: () =>
          import('../../features/ai/ai-translator-page').then((m) => m.AiTranslatorPage),
      },
      {
        path: APP_ROUTES.aiGenerator,
        title: 'ai.genTitle',
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiExerciseGenerator)],
        loadComponent: () =>
          import('../../features/ai/exercise-generator/ai-exercise-generator-page').then(
            (m) => m.AiExerciseGeneratorPage,
          ),
      },
      {
        path: APP_ROUTES.aiRoleplay,
        title: 'ai.roleplayTitle',
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiRoleplay)],
        loadComponent: () =>
          import('../../features/ai/roleplay/ai-roleplay-page').then((m) => m.AiRoleplayPage),
      },
      {
        path: APP_ROUTES.aiWriting,
        title: 'ai.writingTitle',
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiWritingReview)],
        loadComponent: () =>
          import('../../features/ai/writing/ai-writing-page').then((m) => m.AiWritingPage),
      },
      {
        path: APP_ROUTES.aiStudyPlan,
        title: 'nav.aiStudyPlan',
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiTutor)],
        loadComponent: () =>
          import('../../features/ai/study-plan/ai-study-plan-page').then((m) => m.AiStudyPlanPage),
      },
      {
        path: APP_ROUTES.aiSpeaking,
        title: 'ai.speakingTitle',
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiPronunciation)],
        loadComponent: () =>
          import('../../features/ai/speaking/ai-speaking-page').then((m) => m.AiSpeakingPage),
      },
      {
        path: APP_ROUTES.vocabulary,
        title: 'nav.vocabulary',
        loadComponent: () =>
          import('../../features/vocabulary/vocabulary-page').then((m) => m.VocabularyPage),
      },
      {
        path: 'grammar',
        title: 'nav.grammar',
        loadComponent: () =>
          import('../../features/grammar/grammar-page').then((m) => m.GrammarPage),
      },
      {
        path: APP_ROUTES.progress,
        title: 'nav.progress',
        loadComponent: () =>
          import('../../features/progress/progress-page').then((m) => m.ProgressPage),
      },
      {
        path: 'achievements',
        title: 'achievements.title',
        loadComponent: () =>
          import('../../features/achievements/achievements-page').then((m) => m.AchievementsPage),
      },
      {
        path: 'teams',
        title: 'nav.teams',
        loadComponent: () =>
          import('../../features/teams/teams-page').then((m) => m.TeamsPage),
      },
      {
        path: 'community',
        title: 'nav.community',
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
      { path: 'path', redirectTo: APP_ROUTES.learningPath, pathMatch: 'full' },
      { path: 'search', redirectTo: APP_ROUTES.aiTutor, pathMatch: 'full' },
      { path: 'leaderboard', redirectTo: 'community', pathMatch: 'full' },
      { path: 'settings', redirectTo: APP_ROUTES.profile, pathMatch: 'full' },
      {
        path: 'billing',
        pathMatch: 'full',
        redirectTo: () => inject(Router).createUrlTree(['/app', APP_ROUTES.profile], { queryParams: { tab: 'billing' } }),
      },
      {
        path: 'privacy',
        pathMatch: 'full',
        redirectTo: () => inject(Router).createUrlTree(['/app', APP_ROUTES.profile], { queryParams: { tab: 'privacy' } }),
      },
    ],
  },
];
