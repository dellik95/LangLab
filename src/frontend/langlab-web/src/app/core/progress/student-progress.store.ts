import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SessionInvalidation } from '../session/session-invalidation';
import { computed, inject } from '@angular/core';
import { patchState, signalStore, withComputed, withMethods, withState } from '@ngrx/signals';
import { firstValueFrom } from 'rxjs';
import { OfflineStorageService } from '../offline/offline-storage.service';
import { SessionStore } from '../session/session.store';
import { ProgressApiService } from './progress-api.service';
import type { DashboardDto, RewardsSummaryDto } from './progress.models';

interface StudentProgressState {
  readonly rewards: RewardsSummaryDto | null;
  readonly dashboard: Omit<DashboardDto, 'rewards'> | null;
  readonly dashboardStatus: 'idle' | 'loading' | 'ready' | 'error';
  readonly error: string | null;
}

const INITIAL_STATE: StudentProgressState = {
  rewards: null,
  dashboard: null,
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
    totalXp: computed(() => rewards()?.totalXp ?? 0),
    formattedXp: computed(() => formatXpCount(rewards()?.totalXp ?? 0)),
    currentStreak: computed(() => rewards()?.currentStreak ?? 0),
    streakFreezes: computed(() => rewards()?.streakFreezes ?? 0),
    maxStreakFreezes: computed(() => rewards()?.maxStreakFreezes ?? 0),
    todayPoints: computed(() => rewards()?.todayPoints ?? 0),
    dailyGoalPoints: computed(() => rewards()?.dailyGoalPoints ?? 0),
    completedLessonsCount: computed(() => rewards()?.completedLessonsCount ?? 0),
    totalStudyMinutes: computed(() => rewards()?.totalStudyMinutes ?? 0),
    continueLearning: computed(() => dashboard()?.continueLearning ?? null),
    weeklyActivity: computed(() => dashboard()?.weeklyActivity ?? []),
    activeCourses: computed(() => dashboard()?.activeCourses ?? []),
  })),
  withMethods(
    (
      store,
      api = inject(ProgressApiService),
      offlineStorage = inject(OfflineStorageService),
      sessionStore = inject(SessionStore),
    ) => {
      let owner: ReturnType<typeof sessionStore.learningContext> = null;
      let sequence = 0;
      let latestLiveRewards = 0;
      let dashboardRequest = 0;
      let rewardsRequest = 0;

      function reset(): void {
        owner = null;
        dashboardRequest = rewardsRequest = latestLiveRewards = 0;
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
        const request = dashboardRequest = ++sequence;
        const current = () => request === dashboardRequest && context === sessionStore.learningContext();
        patchState(store, { dashboardStatus: 'loading', error: null });

        const live = offlineStorage.isOnline()
          ? await firstValueFrom(api.getDashboard(context.language)).catch(() => null)
          : null;
        if (!current()) return;
        const dashboard = live ?? await snapshot(context.userId, context.language);
        if (!current()) return;
        if (dashboard?.targetLanguage !== context.language || dashboard.rewards?.targetLanguage !== context.language) {
          patchState(store, { dashboardStatus: 'error', error: 'common.errorGeneric' });
          return;
        }

        const { rewards, ...details } = dashboard;
        const accepted = selectRewards(request, rewards, !!live);
        patchState(store, { dashboard: details, rewards: accepted, dashboardStatus: 'ready', error: null });
        if (live && sessionStore.hasOfflineAccess()) {
          void offlineStorage.saveDashboardSnapshot(context.userId, { ...details, rewards: accepted }).catch(() => undefined);
        }
      }

      // Dashboard and summary requests overlap. A cached response can only seed an empty store.
      function selectRewards(request: number, rewards: RewardsSummaryDto, live: boolean): RewardsSummaryDto {
        if (!live || request < latestLiveRewards) return store.rewards() ?? rewards;
        latestLiveRewards = request;
        return rewards;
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
          const request = rewardsRequest = ++sequence;
          const current = () => request === rewardsRequest && context === sessionStore.learningContext();
          const live = offlineStorage.isOnline()
            ? await firstValueFrom(api.getRewardsSummary(context.language)).catch(() => null)
            : null;
          if (!current()) return;
          const rewards = live ?? (await snapshot(context.userId, context.language))?.rewards;
          if (!current() || rewards?.targetLanguage !== context.language) return;
          patchState(store, { rewards: selectRewards(request, rewards, !!live) });
        },
      };
    },
  ),
);
