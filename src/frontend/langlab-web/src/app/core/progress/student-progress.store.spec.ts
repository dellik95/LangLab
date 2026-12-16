import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { SessionStore } from '../session/session.store';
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
    todayStudyMinutes: 10,
    dailyGoalMinutes: 15,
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

  function signIn(id: string, language = 'es') {
    TestBed.inject(SessionStore).setSession({
      accessToken: 'test-' + id, expiresAtUtc: '', user: {
        id, email: 'test@example.com', displayName: 'Student', uiLocale: 'uk',
        activeTargetLanguage: language, roles: ['Student'], onboardingCompleted: true,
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

  it('loads dashboard and applies live completion result cleanly', async () => {
    const apiStub = {
      getDashboard: () => of(sampleDashboard),
      getRewardsSummary: () => of(sampleRewards),
    };

    TestBed.configureTestingModule({
      providers: [{ provide: ProgressApiService, useValue: apiStub }],
    });

    const store = TestBed.inject(StudentProgressStore);
    signIn('alice');
    await store.loadDashboard('es');

    expect(store.totalXp()).toBe(1240);
    expect(store.formattedXp()).toBe('1 240');
    expect(store.currentStreak()).toBe(4);
    expect(store.streakFreezes()).toBe(1);
    expect(store.continueLearning()?.lessonId).toBe('l2');

    store.applyCompletionResult({
      lessonId: 'l2',
      progressPercent: 100,
      isCompleted: true,
      newlyCompleted: true,
      xpAwarded: 20,
      dailyGoalBonusXp: 0,
      totalXp: 1260,
      currentStreak: 5,
      longestStreak: 9,
      streakFreezes: 2,
      updatedAtUtc: '2026-05-10T12:00:00Z',
      completedAtUtc: '2026-05-10T12:00:00Z',
    });

    expect(store.totalXp()).toBe(1260);
    expect(store.currentStreak()).toBe(5);
    expect(store.streakFreezes()).toBe(2);
    expect(store.completedLessonsCount()).toBe(7);

    store.reset();
    expect(store.totalXp()).toBe(0);
    expect(store.continueLearning()).toBeNull();
  });
});
