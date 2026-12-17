import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SessionInvalidation } from '../session/session-invalidation';
import { computed, inject } from '@angular/core';
import { patchState, signalStore, withComputed, withMethods, withState } from '@ngrx/signals';
import { firstValueFrom } from 'rxjs';
import { OfflineStorageService } from '../offline/offline-storage.service';
import { SessionStore } from '../session/session.store';
import { ProgressApiService } from './progress-api.service';
import {
  DashboardDto,
  LessonCompletionResultDto,
  RewardsSummaryDto,
} from './progress.models';

interface StudentProgressState {
  readonly rewards: RewardsSummaryDto | null;
  readonly dashboard: DashboardDto | null;
  readonly loadingRewards: boolean;
  readonly dashboardStatus: 'idle' | 'loading' | 'ready' | 'error';
  readonly error: string | null;
}

const INITIAL_STATE: StudentProgressState = {
  rewards: null,
  dashboard: null,
  loadingRewards: false,
  dashboardStatus: 'idle',
  error: null,
};

export function formatXpCount(xp: number): string {
  return Math.max(0, Math.round(xp))
    .toString()
    .replace(/\B(?=(\d{3})+(?!\d))/g, ' ');
}

export const StudentProgressStore = signalStore(
  { providedIn: 'root' },
  withState<StudentProgressState>(INITIAL_STATE),
  withComputed(({ rewards, dashboard, dashboardStatus }) => ({
    loadingDashboard: computed(() => dashboardStatus() === 'loading'),
    totalXp: computed(() => rewards()?.totalXp ?? dashboard()?.rewards.totalXp ?? 0),
    formattedXp: computed(() => formatXpCount(rewards()?.totalXp ?? dashboard()?.rewards.totalXp ?? 0)),
    currentStreak: computed(() => rewards()?.currentStreak ?? dashboard()?.rewards.currentStreak ?? 0),
    longestStreak: computed(() => rewards()?.longestStreak ?? dashboard()?.rewards.longestStreak ?? 0),
    streakFreezes: computed(() => rewards()?.streakFreezes ?? dashboard()?.rewards.streakFreezes ?? 0),
    maxStreakFreezes: computed(() => rewards()?.maxStreakFreezes ?? dashboard()?.rewards.maxStreakFreezes ?? 2),
    weeklyActiveDays: computed(() => rewards()?.weeklyActiveDays ?? dashboard()?.rewards.weeklyActiveDays ?? 0),
    weeklyDaysForFreeze: computed(() => rewards()?.weeklyDaysForFreeze ?? dashboard()?.rewards.weeklyDaysForFreeze ?? 5),
    todayStudyMinutes: computed(() => rewards()?.todayStudyMinutes ?? dashboard()?.rewards.todayStudyMinutes ?? 0),
    dailyGoalMinutes: computed(() => rewards()?.dailyGoalMinutes ?? dashboard()?.rewards.dailyGoalMinutes ?? 15),
    dailyGoalMetToday: computed(() => rewards()?.dailyGoalMetToday ?? dashboard()?.rewards.dailyGoalMetToday ?? false),
    completedLessonsCount: computed(
      () => rewards()?.completedLessonsCount ?? dashboard()?.rewards.completedLessonsCount ?? 0,
    ),
    totalStudyMinutes: computed(() => rewards()?.totalStudyMinutes ?? dashboard()?.rewards.totalStudyMinutes ?? 0),
    continueLearning: computed(() => dashboard()?.continueLearning ?? null),
    weeklyActivity: computed(() => dashboard()?.weeklyActivity ?? []),
    activeCourses: computed(() => dashboard()?.activeCourses ?? []),
    recentActivity: computed(() => dashboard()?.recentActivity ?? []),
  })),
  withMethods(
    (
      store,
      api = inject(ProgressApiService),
      offlineStorage = inject(OfflineStorageService),
      sessionStore = inject(SessionStore),
    ) => {
      let owner: ReturnType<typeof sessionStore.learningContext> = null;
      let dashboardRequest = 0;
      let rewardsRequest = 0;

      function reset(): void {
        owner = null;
        dashboardRequest++;
        rewardsRequest++;
        patchState(store, INITIAL_STATE);
      }

      inject(SessionInvalidation).progress.pipe(takeUntilDestroyed()).subscribe(reset);

      function selectOwner(language?: string) {
        const current = sessionStore.learningContext();
        if (owner !== current) {
          reset();
          owner = current;
        }
        return !language || current?.language === language ? current : null;
      }

      async function snapshot(userId: string, language: string) {
        if (!sessionStore.hasOfflineAccess()) return null;
        const saved = await offlineStorage.readDashboardSnapshot(userId).catch(() => null);
        return saved?.targetLanguage === language ? saved : null;
      }

      async function loadDashboard(language?: string): Promise<void> {
        const context = selectOwner(language);
        if (!context) return;
        const request = ++dashboardRequest;
        const current = () => request === dashboardRequest && context === sessionStore.learningContext();
        patchState(store, { dashboardStatus: 'loading', error: null });

        let dashboard: DashboardDto | null = null;
        if (offlineStorage.isOnline()) {
          dashboard = await firstValueFrom(api.getDashboard(context.language)).catch(() => null);
          if (!current()) return;
          if (dashboard && sessionStore.hasOfflineAccess()) {
            void offlineStorage.saveDashboardSnapshot(context.userId, dashboard);
          }
        }
        dashboard ??= await snapshot(context.userId, context.language);
        if (!current()) return;
        if (!dashboard) {
          patchState(store, { dashboardStatus: 'error', error: 'common.errorGeneric' });
          return;
        }
        patchState(store, { dashboard, rewards: dashboard.rewards, dashboardStatus: 'ready', error: null });
      }

      return {
        reset,
        loadDashboard,
        ensureDashboard(language?: string): Promise<void> {
          const context = selectOwner(language);
          if (!context || store.dashboardStatus() !== 'idle') return Promise.resolve();
          return loadDashboard(context.language);
        },

        async loadRewards(language?: string): Promise<void> {
          const context = selectOwner(language);
          if (!context) return;
          const request = ++rewardsRequest;
          const current = () => request === rewardsRequest && context === sessionStore.learningContext();
          patchState(store, { loadingRewards: true });
          let rewards = offlineStorage.isOnline()
            ? await firstValueFrom(api.getRewardsSummary(context.language)).catch(() => null)
            : null;
          if (!current()) return;
          rewards ??= (await snapshot(context.userId, context.language))?.rewards ?? null;
          if (!current()) return;
          patchState(store, { loadingRewards: false, ...(rewards && { rewards }) });
        },

        applyCompletionResult(result: LessonCompletionResultDto): void {
          const current = store.rewards();
          if (!current) {
            return;
          }

          patchState(store, {
            rewards: {
              ...current,
              totalXp: result.totalXp,
              currentStreak: result.currentStreak,
              longestStreak: result.longestStreak,
              streakFreezes: result.streakFreezes,
              completedLessonsCount: result.newlyCompleted
                ? current.completedLessonsCount + 1
                : current.completedLessonsCount,
            },
          });
        },
      };
    },
  ),
);
