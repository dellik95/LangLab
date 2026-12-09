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
  readonly loadingDashboard: boolean;
  readonly error: string | null;
}

const INITIAL_STATE: StudentProgressState = {
  rewards: null,
  dashboard: null,
  loadingRewards: false,
  loadingDashboard: false,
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
  withComputed(({ rewards, dashboard }) => ({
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
    ) => ({
      async loadRewards(language?: string): Promise<void> {
        const userId = sessionStore.user()?.id;
        if (!offlineStorage.isOnline() && userId && sessionStore.hasOfflineAccess()) {
          const cached = await offlineStorage.readDashboardSnapshot(userId);
          if (cached) {
            patchState(store, {
              dashboard: store.dashboard() ?? cached,
              rewards: cached.rewards,
              loadingRewards: false,
            });
          }
          return;
        }

        patchState(store, { loadingRewards: true, error: null });
        try {
          const rewards = await firstValueFrom(api.getRewardsSummary(language));
          patchState(store, { rewards, loadingRewards: false });
        } catch {
          if (userId && sessionStore.hasOfflineAccess()) {
            const cached = await offlineStorage.readDashboardSnapshot(userId);
            if (cached) {
              patchState(store, {
                dashboard: store.dashboard() ?? cached,
                rewards: cached.rewards,
                loadingRewards: false,
              });
              return;
            }
          }
          patchState(store, { loadingRewards: false });
        }
      },

      async loadDashboard(language?: string): Promise<void> {
        const userId = sessionStore.user()?.id;
        if (!offlineStorage.isOnline() && userId && sessionStore.hasOfflineAccess()) {
          const cached = await offlineStorage.readDashboardSnapshot(userId);
          if (cached) {
            patchState(store, {
              dashboard: cached,
              rewards: cached.rewards,
              loadingDashboard: false,
              error: null,
            });
            return;
          }
        }

        patchState(store, { loadingDashboard: true, error: null });
        try {
          const dashboard = await firstValueFrom(api.getDashboard(language));
          patchState(store, {
            dashboard,
            rewards: dashboard.rewards,
            loadingDashboard: false,
          });
          if (userId && sessionStore.hasOfflineAccess()) {
            void offlineStorage.saveDashboardSnapshot(userId, dashboard);
          }
        } catch {
          if (userId && sessionStore.hasOfflineAccess()) {
            const cached = await offlineStorage.readDashboardSnapshot(userId);
            if (cached) {
              patchState(store, {
                dashboard: cached,
                rewards: cached.rewards,
                loadingDashboard: false,
                error: null,
              });
              return;
            }
          }
          patchState(store, {
            loadingDashboard: false,
            error: 'common.errorGeneric',
          });
        }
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

      reset(): void {
        patchState(store, INITIAL_STATE);
      },
    }),
  ),
);
