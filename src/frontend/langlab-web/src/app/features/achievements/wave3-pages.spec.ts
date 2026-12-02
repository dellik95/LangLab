import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AiApiService } from '../../core/ai/ai-api.service';
import { StudyPlansOverviewDto } from '../../core/ai/ai.models';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import { AchievementsPage } from './achievements-page';
import { AiStudyPlanPage } from '../ai/study-plan/ai-study-plan-page';
import { GrammarPage } from '../grammar/grammar-page';

describe('M3 Wave 3 Pages (Study Plan #43, Grammar, Achievements)', () => {
  it('GrammarPage switches topics and renders Spanish formula + examples with lang="es"', () => {
    TestBed.configureTestingModule({
      imports: [GrammarPage],
      providers: [provideRouter([])],
    });

    const fixture = TestBed.createComponent(GrammarPage);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('Me levanto a las siete.');

    const topicButtons = fixture.nativeElement.querySelectorAll('aside nav button') as NodeListOf<HTMLButtonElement>;
    topicButtons[1].click(); // Ser vs Estar
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Soy de Ucrania');
    expect(fixture.nativeElement.querySelector('[lang="es"]')).not.toBeNull();
  });

  it('AchievementsPage renders KPI cards and filters achievements by category', async () => {
    const vocabStub = {
      getDictionary: () =>
        of({
          targetLanguage: 'es',
          summary: { totalWords: 52, dueCount: 2, masteredCount: 10, addedThisWeek: 5 },
          topics: [],
          items: [],
        }),
    };

    TestBed.configureTestingModule({
      imports: [AchievementsPage],
      providers: [provideRouter([]), { provide: VocabularyApiService, useValue: vocabStub }],
    });

    const fixture = TestBed.createComponent(AchievementsPage);
    fixture.detectChanges();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    const allCards = fixture.nativeElement.querySelectorAll('article');
    expect(allCards.length).toBe(9);

    const filterBtns = fixture.nativeElement.querySelectorAll('[role="group"] button') as NodeListOf<HTMLButtonElement>;
    filterBtns[2].click(); // Streaks
    fixture.detectChanges();

    const streakCards = fixture.nativeElement.querySelectorAll('article');
    expect(streakCards.length).toBe(2);
  });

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
      providers: [provideRouter([]), { provide: AiApiService, useValue: aiStub }],
    });

    const fixture = TestBed.createComponent(AiStudyPlanPage);
    fixture.detectChanges();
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
    const acceptBtn = buttons.find((b) => (b.textContent ?? '').includes('Прийняти') || (b.textContent ?? '').includes('Accept'));
    expect(acceptBtn).toBeDefined();
    acceptBtn!.click();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('Активний');
  });
});
