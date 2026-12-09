import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AiApiService } from '../../core/ai/ai-api.service';
import { StudyPlansOverviewDto } from '../../core/ai/ai.models';
import { Wave5LearningApiService } from '../../core/learning/wave5-learning-api.service';
import { AchievementsPage } from './achievements-page';
import { AiStudyPlanPage } from '../ai/study-plan/ai-study-plan-page';
import { GrammarPage } from '../grammar/grammar-page';

describe('M3 Wave 3/5 Pages (Study Plan #43, Grammar #36, Achievements #33)', () => {
  it('GrammarPage loads DB topics, switches topics, and renders Spanish formula + examples with lang="es"', async () => {
    const learningStub = {
      listGrammarTopics: () =>
        of([
          {
            id: 'g-1',
            targetLanguage: 'es',
            slug: 'presente-regular',
            titleUk: 'Теперішній час',
            titleEn: 'Present Tense',
            category: 'tenses',
            levelCode: 'A1',
            summaryUk: 'Правильні дієслова',
            summaryEn: 'Regular verbs',
            formula: '-AR: -o, -as, -a',
            exampleCount: 1,
            exerciseCount: 2,
            status: 'Published',
          },
          {
            id: 'g-2',
            targetLanguage: 'es',
            slug: 'ser-vs-estar',
            titleUk: 'Ser vs Estar',
            titleEn: 'Ser vs Estar',
            category: 'verbs',
            levelCode: 'A1',
            summaryUk: 'Два дієслова бути',
            summaryEn: 'Two verbs to be',
            formula: 'SER: soy, eres | ESTAR: estoy, estás',
            exampleCount: 1,
            exerciseCount: 2,
            status: 'Published',
          },
        ]),
      getGrammarTopic: (slug: string) =>
        of(
          slug === 'ser-vs-estar'
            ? {
                id: 'g-2',
                targetLanguage: 'es',
                slug: 'ser-vs-estar',
                titleUk: 'Ser vs Estar',
                titleEn: 'Ser vs Estar',
                category: 'verbs',
                levelCode: 'A1',
                summaryUk: 'Два дієслова бути',
                summaryEn: 'Two verbs to be',
                explanationUk: 'Пояснення ser vs estar',
                explanationEn: 'Explanation',
                formula: 'SER: soy, eres | ESTAR: estoy, estás',
                rules: [],
                commonMistakes: [],
                examples: [
                  {
                    id: 'ex-2',
                    targetText: 'Soy de Ucrania.',
                    translationUk: 'Я з України.',
                    translationEn: 'I am from Ukraine.',
                    noteUk: null,
                    noteEn: null,
                  },
                ],
                linkedExerciseCount: 2,
                status: 'Published',
              }
            : {
                id: 'g-1',
                targetLanguage: 'es',
                slug: 'presente-regular',
                titleUk: 'Теперішній час',
                titleEn: 'Present Tense',
                category: 'tenses',
                levelCode: 'A1',
                summaryUk: 'Правильні дієслова',
                summaryEn: 'Regular verbs',
                explanationUk: 'Пояснення',
                explanationEn: 'Explanation',
                formula: '-AR: -o, -as, -a',
                rules: [],
                commonMistakes: [],
                examples: [
                  {
                    id: 'ex-1',
                    targetText: 'Me levanto a las siete.',
                    translationUk: 'Я встаю о сьомій.',
                    translationEn: 'I wake up at seven.',
                    noteUk: null,
                    noteEn: null,
                  },
                ],
                linkedExerciseCount: 2,
                status: 'Published',
              },
        ),
    };

    TestBed.configureTestingModule({
      imports: [GrammarPage],
      providers: [provideRouter([]), { provide: Wave5LearningApiService, useValue: learningStub }],
    });

    const fixture = TestBed.createComponent(GrammarPage);
    fixture.detectChanges();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('Me levanto a las siete.');

    const topicButtons = fixture.nativeElement.querySelectorAll('aside nav button') as NodeListOf<HTMLButtonElement>;
    topicButtons[1].click(); // Ser vs Estar
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Soy de Ucrania');
    expect(fixture.nativeElement.querySelector('[lang="es"]')).not.toBeNull();
  });

  it('AchievementsPage renders KPI cards, daily challenges, and filters achievements by category', async () => {
    const learningStub = {
      getAchievements: () =>
        of({
          targetLanguage: 'es',
          totalXp: 210,
          currentStreak: 4,
          longestStreak: 7,
          levelNumber: 2,
          levelXpProgress: 60,
          levelXpTarget: 150,
          unlockedCount: 2,
          totalCount: 3,
          achievements: [
            {
              id: 'a-1',
              code: 'first_lesson',
              category: 'progress',
              icon: '📖',
              titleUk: 'Перший крок',
              titleEn: 'First Step',
              descriptionUk: 'Завершіть урок.',
              descriptionEn: 'Finish a lesson.',
              progressValue: 1,
              targetValue: 1,
              progressPercent: 100,
              xpReward: 25,
              isUnlocked: true,
              unlockedAtUtc: '2026-12-01T10:00:00Z',
            },
            {
              id: 'a-2',
              code: 'streak_3',
              category: 'consistency',
              icon: '🔥',
              titleUk: 'Ритм 3 дні',
              titleEn: '3-Day Rhythm',
              descriptionUk: '3 дні поспіль.',
              descriptionEn: '3 days in a row.',
              progressValue: 3,
              targetValue: 3,
              progressPercent: 100,
              xpReward: 30,
              isUnlocked: true,
              unlockedAtUtc: '2026-12-02T10:00:00Z',
            },
            {
              id: 'a-3',
              code: 'streak_7',
              category: 'consistency',
              icon: '⚡',
              titleUk: 'Тижнева серія',
              titleEn: '7-Day Streak',
              descriptionUk: '7 днів поспіль.',
              descriptionEn: '7 days in a row.',
              progressValue: 4,
              targetValue: 7,
              progressPercent: 57,
              xpReward: 75,
              isUnlocked: false,
              unlockedAtUtc: null,
            },
          ],
        }),
      getTodayChallenges: () =>
        of({
          targetLanguage: 'es',
          localDate: '2026-12-06',
          completedCount: 1,
          totalCount: 1,
          challenges: [
            {
              id: 'c-1',
              code: 'daily_xp_30',
              titleUk: 'Здобудьте 30 XP сьогодні',
              titleEn: 'Earn 30 XP Today',
              descriptionUk: 'Пройдіть урок.',
              descriptionEn: 'Complete a lesson.',
              progressValue: 30,
              targetValue: 30,
              progressPercent: 100,
              xpReward: 15,
              isCompleted: true,
              completedAtUtc: '2026-12-06T09:00:00Z',
            },
          ],
        }),
    };

    TestBed.configureTestingModule({
      imports: [AchievementsPage],
      providers: [provideRouter([]), { provide: Wave5LearningApiService, useValue: learningStub }],
    });

    const fixture = TestBed.createComponent(AchievementsPage);
    fixture.detectChanges();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('Здобудьте 30 XP сьогодні');
    const filterBtns = fixture.nativeElement.querySelectorAll('[role="group"] button') as NodeListOf<HTMLButtonElement>;
    filterBtns[2].click(); // Consistency / Streaks
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('Ритм 3 дні');
    expect(fixture.nativeElement.textContent as string).not.toContain('Перший крок');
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
