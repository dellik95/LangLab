import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { learningOptionsFixture } from '../../../core/languages/learning-options.fixture';
import { SessionStore } from '../../../core/session/session.store';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { StudyPlanApi } from '../../../core/ai/study-plan-api.service';
import { StudyPlansOverviewDto } from '../../../core/ai/ai.models';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { AiStudyPlanPage } from './ai-study-plan-page';

describe('AiStudyPlanPage', () => {
  it('AiStudyPlanPage generates draft plan within daily cap and accepts it as active', async () => {
    const draftOverview: StudyPlansOverviewDto = {
      activePlan: null,
      draftPlan: {
        id: 'plan-1',
        targetLanguage: 'es',
        instructionLocale: 'uk',
        levelCode: 'A1',
        version: 1,
        dailyMinutesBudget: 10,
        fromDate: '2026-12-02',
        toDate: '2026-12-08',
        state: 'Draft',
        rationale: 'Збалансований план на 10 хв/день.',
        promptVersion: 'study-planner-v1',
        model: 'gpt-4.1-nano',
        traceId: 'trace-p1',
        createdAtUtc: '2026-12-02T11:00:00Z',
        acceptedAtUtc: null,
        items: [
          {
            id: 'item-1',
            scheduledDate: '2026-12-02',
            dayIndex: 1,
            position: 1,
            activityType: 'lesson',
            title: 'Saludos',
            contentId: 'lesson-1',
            routePath: '/app/lessons/lesson-1',
            minutes: 7,
            reason: 'Основний урок.',
            isCompleted: false,
            completedAtUtc: null,
          },
        ],
      },
    };

    const acceptedOverview: StudyPlansOverviewDto = {
      activePlan: { ...draftOverview.draftPlan!, state: 'Active' },
      draftPlan: null,
    };

    const aiStub = {
      getCurrentStudyPlan: () => of({ activePlan: null, draftPlan: null }),
      generateStudyPlan: () => of(draftOverview),
      acceptStudyPlan: () => of(acceptedOverview),
      toggleStudyPlanItem: () => of({ ...draftOverview.draftPlan!.items[0], isCompleted: true }),
    };

    TestBed.configureTestingModule({
      imports: [AiStudyPlanPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), { provide: StudyPlanApi, useValue: aiStub }],
    });

    TestBed.inject(SessionStore).setSession({
      accessToken: 'token', expiresAtUtc: '', user: {
        id: 'student', email: 'learner@example.com', displayName: 'Student', roles: ['Student'],
        uiLocale: 'uk', activeTargetLanguage: 'es', onboardingCompleted: true,
      },
    });
    const fixture = TestBed.createComponent(AiStudyPlanPage);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne('/api/languages/options').flush(learningOptionsFixture);
    await fixture.whenStable();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('Saludos');
    expect(fixture.nativeElement.textContent as string).toContain('10');

    // Click Accept plan
    const buttons = Array.from(fixture.nativeElement.querySelectorAll('ll-button button')) as HTMLButtonElement[];
    const i18n = TestBed.inject(I18nStore);
    const acceptBtn = buttons.find((b) => b.textContent?.trim() === i18n.translate('ai.planAcceptBtn'));
    expect(acceptBtn).toBeDefined();
    acceptBtn!.click();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    const badges = fixture.nativeElement.querySelectorAll('ll-badge') as NodeListOf<HTMLElement>;
    expect(Array.from(badges, (badge) => badge.textContent?.trim())).toContain(i18n.translate('ai.planStateActive'));
  });
});
