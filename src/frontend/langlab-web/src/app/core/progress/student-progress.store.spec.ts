import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { OfflineStorageService } from '../offline/offline-storage.service';
import { ENTITLEMENT_KEYS, SessionStore } from '../session/session.store';
import { ProgressApiService } from './progress-api.service';
import { DashboardDto, RewardsSummaryDto } from './progress.models';
import { formatXpCount, StudentProgressStore } from './student-progress.store';

describe('StudentProgressStore', () => {
  const sampleRewards: RewardsSummaryDto = {
    targetLanguage: 'es',
    totalXp: 1240,
    currentStreak: 4,
    longestStreak: 9,
    streakFreezes: 1,
    maxStreakFreezes: 2,
    weeklyActiveDays: 4,
    weeklyDaysForFreeze: 5,
    todayPoints: 30,
    dailyGoalPoints: 50,
    dailyGoalMetToday: false,
    completedLessonsCount: 6,
    totalStudyMinutes: 95,
  };

  const sampleDashboard: DashboardDto = {
    targetLanguage: 'es',
    rewards: sampleRewards,
    continueLearning: {
      courseId: 'c1',
      courseSlug: 'spanish-starter-a1',
      courseTitle: 'Spanish A1',
      courseLevelCode: 'A1',
      moduleId: 'm1',
      moduleTitle: 'Module 1',
      lessonId: 'l2',
      lessonTitle: 'Lesson 2',
      lastSectionId: 'sec-1',
      lessonProgressPercent: 40,
      courseProgressPercent: 25,
      courseCompletedLessons: 4,
      courseTotalLessons: 16,
    },
    weeklyActivity: [],
    activeCourses: [],
    recentActivity: [],
  };

  function signIn(id: string, language = 'es', offline = false) {
    TestBed.inject(SessionStore).setSession({
      accessToken: 'test-' + id, expiresAtUtc: '', user: {
        id, email: 'test@example.com', displayName: 'Student', uiLocale: 'uk',
        activeTargetLanguage: language, roles: ['Student'], onboardingCompleted: true,
        entitlements: { [ENTITLEMENT_KEYS.mobileOffline]: offline },
      },
    });
  }

  it('treats a successful empty dashboard as ready and reserves the request before waiting', async () => {
    const source = new Subject<DashboardDto>();
    const getDashboard = vi.fn(() => source);
    TestBed.configureTestingModule({ providers: [{ provide: ProgressApiService, useValue: { getDashboard } }] });
    const store = TestBed.inject(StudentProgressStore);
    signIn('alice');
    const pending = store.ensureDashboard('es');
    expect(store.dashboardStatus()).toBe('loading');
    void store.ensureDashboard('es');
    source.next(sampleDashboard);
    await pending;
    signIn('alice');
    await store.ensureDashboard('es');
    expect(store.dashboardStatus()).toBe('ready');
    expect(getDashboard).toHaveBeenCalledTimes(1);
  });

  it('retries failures only on explicit reload', async () => {
    const getDashboard = vi.fn().mockReturnValueOnce(throwError(() => new Error('unavailable')))
      .mockReturnValue(of(sampleDashboard));
    TestBed.configureTestingModule({ providers: [{ provide: ProgressApiService, useValue: { getDashboard } }] });
    const store = TestBed.inject(StudentProgressStore);
    signIn('alice');
    await store.ensureDashboard();
    await store.ensureDashboard();
    expect(store.dashboardStatus()).toBe('error');
    expect(getDashboard).toHaveBeenCalledTimes(1);
    await store.loadDashboard();
    expect(store.dashboardStatus()).toBe('ready');
    expect(store.error()).toBeNull();
    expect(getDashboard).toHaveBeenCalledTimes(2);
  });

  it('discards late results after a language change, logout and another login', async () => {
    const spanish = new Subject<DashboardDto>();
    const french = new Subject<DashboardDto>();
    const getDashboard = vi.fn().mockReturnValueOnce(spanish).mockReturnValueOnce(french)
      .mockReturnValueOnce(of({ ...sampleDashboard, continueLearning: null }));
    TestBed.configureTestingModule({ providers: [{ provide: ProgressApiService, useValue: { getDashboard } }] });
    const store = TestBed.inject(StudentProgressStore);
    signIn('alice');
    const first = store.ensureDashboard();
    signIn('alice', 'fr');
    const second = store.ensureDashboard('fr');
    spanish.next(sampleDashboard);
    await first;
    expect(store.dashboard()).toBeNull();
    TestBed.inject(SessionStore).clearSession();
    signIn('bob');
    await store.ensureDashboard();
    french.next({ ...sampleDashboard, targetLanguage: 'fr' });
    await second;
    expect(store.dashboard()?.targetLanguage).toBe('es');
    expect(store.continueLearning()).toBeNull();
    expect(getDashboard.mock.calls).toEqual([['es'], ['fr'], ['es']]);
  });

  it('formats XP with space thousands separators', () => {
    expect(formatXpCount(0)).toBe('0');
    expect(formatXpCount(20)).toBe('20');
    expect(formatXpCount(1240)).toBe('1 240');
    expect(formatXpCount(10500)).toBe('10 500');
  });

  it('retains newer summary values when the dashboard arrives last', async () => {
    const pending = new Subject<DashboardDto>();
    const rewards = { ...sampleRewards, totalXp: 1260, currentStreak: 5, completedLessonsCount: 7 };
    TestBed.configureTestingModule({ providers: [{ provide: ProgressApiService, useValue: {
      getDashboard: () => pending, getRewardsSummary: () => of(rewards),
    } }] });
    const store = TestBed.inject(StudentProgressStore);
    signIn('alice');
    const first = store.loadDashboard();
    await store.loadRewards();
    pending.next(sampleDashboard);
    await first;

    expect(store.continueLearning()?.lessonId).toBe('l2');
    expect(store.totalXp()).toBe(1260);
    expect(store.formattedXp()).toBe('1 260');
    expect(store.currentStreak()).toBe(5);
    expect(store.completedLessonsCount()).toBe(7);
    store.reset();
    expect(store.totalXp()).toBe(0);
    expect(store.continueLearning()).toBeNull();
  });

  it('ignores an older summary even if it has more completed lessons than the refreshed dashboard', async () => {
    const pending = new Subject<RewardsSummaryDto>();
    TestBed.configureTestingModule({ providers: [{ provide: ProgressApiService, useValue: {
      getDashboard: () => of(sampleDashboard), getRewardsSummary: () => pending,
    } }] });
    const store = TestBed.inject(StudentProgressStore);
    signIn('alice');
    const first = store.loadRewards();
    await store.loadDashboard();
    pending.next({ ...sampleRewards, totalXp: 900, completedLessonsCount: 7 });
    await first;
    expect(store.totalXp()).toBe(1240);
    expect(store.completedLessonsCount()).toBe(6);
  });

  it('keeps live rewards when only a cached dashboard is available', async () => {
    TestBed.configureTestingModule({ providers: [
      { provide: OfflineStorageService, useValue: {
        isOnline: () => true, readDashboardSnapshot: async () => sampleDashboard,
      } },
      { provide: ProgressApiService, useValue: {
        getDashboard: () => throwError(() => new Error('unavailable')),
        getRewardsSummary: () => of({ ...sampleRewards, totalXp: 1300 }),
      } },
    ] });
    const store = TestBed.inject(StudentProgressStore);
    signIn('alice', 'es', true);
    await store.loadRewards();
    await store.loadDashboard();
    expect(store.dashboardStatus()).toBe('ready');
    expect(store.totalXp()).toBe(1300);
  });

  it('rejects rewards from another target language', async () => {
    const rewards = { ...sampleRewards, targetLanguage: 'fr' };
    TestBed.configureTestingModule({ providers: [{ provide: ProgressApiService, useValue: {
      getDashboard: () => of({ ...sampleDashboard, rewards }), getRewardsSummary: () => of(rewards),
    } }] });
    const store = TestBed.inject(StudentProgressStore);
    signIn('alice');
    await store.loadDashboard();
    await store.loadRewards();
    expect(store.dashboardStatus()).toBe('error');
    expect(store.rewards()).toBeNull();
  });
});
