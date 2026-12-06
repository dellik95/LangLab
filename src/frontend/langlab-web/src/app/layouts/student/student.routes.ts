import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { entitlementGuard } from '../../core/guards/auth.guards';
import { ENTITLEMENT_KEYS } from '../../core/session/session.store';
import { AchievementsPage } from '../../features/achievements/achievements-page';
import { AiTranslatorPage } from '../../features/ai/ai-translator-page';
import { AiExerciseGeneratorPage } from '../../features/ai/exercise-generator/ai-exercise-generator-page';
import { AiRoleplayPage } from '../../features/ai/roleplay/ai-roleplay-page';
import { AiSpeakingPage } from '../../features/ai/speaking/ai-speaking-page';
import { AiStudyPlanPage } from '../../features/ai/study-plan/ai-study-plan-page';
import { AiTutorPage } from '../../features/ai/tutor/ai-tutor-page';
import { AiWritingPage } from '../../features/ai/writing/ai-writing-page';
import { CatalogPage } from '../../features/catalog/catalog-page';
import { CourseDetailPage } from '../../features/catalog/course-detail-page';
import { StudentDashboardPage } from '../../features/dashboard/student-dashboard-page';
import { GrammarPage } from '../../features/grammar/grammar-page';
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
import { TeamsPage } from '../../features/teams/teams-page';
import { CommunityLeaderboardPage } from '../../features/community/community-leaderboard-page';
import { OfflineCoursesPage } from '../../features/offline/offline-courses-page';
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
        path: APP_ROUTES.aiStudyPlan,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiTutor)],
        component: AiStudyPlanPage,
      },
      {
        path: APP_ROUTES.aiSpeaking,
        canActivate: [entitlementGuard(ENTITLEMENT_KEYS.aiPronunciation)],
        component: AiSpeakingPage,
      },
      {
        path: APP_ROUTES.vocabulary,
        component: VocabularyPage,
      },
      {
        path: 'grammar',
        component: GrammarPage,
      },
      {
        path: APP_ROUTES.progress,
        component: ProgressPage,
      },
      {
        path: 'achievements',
        component: AchievementsPage,
      },
      {
        path: 'teams',
        component: TeamsPage,
      },
      {
        path: 'community',
        component: CommunityLeaderboardPage,
      },
      {
        path: 'offline',
        component: OfflineCoursesPage,
      },
    ],
  },
];
