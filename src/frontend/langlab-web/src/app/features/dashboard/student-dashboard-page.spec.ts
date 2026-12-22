import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { StudyPlanApi } from '../../core/ai/study-plan-api.service';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { MistakesApiService } from '../../core/practice/mistakes-api.service';
import { ProfileApiService } from '../../core/profile/profile-api.service';
import { ProgressApiService } from '../../core/progress/progress-api.service';
import { SessionStore } from '../../core/session/session.store';
import { StudentDashboardPage } from './student-dashboard-page';

describe('student dashboard sections', () => {
  it('keeps the active rewards and course when goals, mistakes and the study plan fail', async () => {
    const failed = () => throwError(() => new Error('offline'));
    const getDashboard = vi.fn((language: string) => of({
      targetLanguage: language, rewards: { targetLanguage: language, totalXp: 230, todayPoints: 0, dailyGoalPoints: 0 },
      continueLearning: { courseTitle: 'Course', courseSlug: 'one', lessonId: 'l', lessonTitle: 'Lesson ' + language },
      activeCourses: [], recentActivity: [], weeklyActivity: [],
    }));
    TestBed.configureTestingModule({ providers: [
      provideRouter([]), { provide: StudyPlanApi, useValue: { getCurrentStudyPlan: failed } },
      { provide: MistakesApiService, useValue: { getMistakes: failed } },
      { provide: ProfileApiService, useValue: { getProfile: failed } },
      { provide: OfflineStorageService, useValue: { isOnline: () => true, saveDashboardSnapshot: vi.fn().mockResolvedValue(undefined) } },
      { provide: ProgressApiService, useValue: { getDashboard } },
    ] });
    const signIn = (language: string) => TestBed.inject(SessionStore).setSession({
      accessToken: 'test', expiresAtUtc: '', user: {
        id: 'student', email: 'test@example.com', displayName: 'Student', uiLocale: 'uk', planCode: 'pro',
        activeTargetLanguage: language, roles: ['Student'], onboardingCompleted: true,
      },
    });
    signIn('es');
    const fixture = TestBed.createComponent(StudentDashboardPage);
    fixture.detectChanges();
    await fixture.whenStable();
    const page = fixture.componentInstance;
    await vi.waitFor(() => expect(page['progressStore'].totalXp()).toBe(230));
    fixture.detectChanges();
    expect(page['progressStore'].dashboardStatus()).toBe('ready');
    expect(fixture.nativeElement.textContent).toContain('Lesson es');
    expect(fixture.nativeElement.querySelector('ll-dashboard-plan ll-state-box')).not.toBeNull();
    signIn('de');
    await fixture.whenStable();
    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(fixture.nativeElement.textContent).toContain('Lesson de');
    });
    expect(fixture.nativeElement.textContent).not.toContain('Lesson es');
    expect(getDashboard).toHaveBeenCalledTimes(2);
  });
});
