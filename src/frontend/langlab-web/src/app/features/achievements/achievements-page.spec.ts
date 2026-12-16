import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { AchievementsApiService } from '../../core/learning/achievements-api.service';
import { AchievementsPage } from './achievements-page';

describe('AchievementsPage', () => {
  it.each([
    { locale: 'uk', challenge: 'Здобудьте 30 XP сьогодні', streak: 'Ритм 3 дні', first: 'Перший крок' },
    { locale: 'en', challenge: 'Earn 30 XP Today', streak: '3-Day Rhythm', first: 'First Step' },
  ] as const)('renders challenges and filters achievements in $locale', async ({ locale, challenge, streak, first }) => {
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
      providers: [provideRouter([]), { provide: AchievementsApiService, useValue: learningStub }],
    });

    TestBed.inject(I18nStore).setLocale(locale);
    const fixture = TestBed.createComponent(AchievementsPage);
    fixture.detectChanges();
    await expect.poll(() => {
      fixture.detectChanges();
      return fixture.nativeElement.textContent as string;
    }).toContain(challenge);
    const filterBtns = fixture.nativeElement.querySelectorAll('[role="group"] button') as NodeListOf<HTMLButtonElement>;
    filterBtns[2].click(); // Consistency / Streaks
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain(streak);
    expect(fixture.nativeElement.textContent as string).not.toContain(first);
  });

  it('keeps zero-activity achievements available if the daily challenge fails', async () => {
    TestBed.configureTestingModule({ providers: [
      { provide: AchievementsApiService, useValue: {
        getAchievements: () => of({ totalXp: 0, totalCount: 0, unlockedCount: 0, levelXpTarget: 0, achievements: [] }),
        getTodayChallenges: () => throwError(() => new Error('offline')),
      } },
    ] });
    const fixture = TestBed.createComponent(AchievementsPage);
    fixture.detectChanges();
    await fixture.whenStable();
    expect(fixture.componentInstance['levelProgressPercent']()).toBe(0);
    expect(fixture.componentInstance['daily'].error()).toBeTruthy();
    expect(fixture.componentInstance['awards'].hasValue()).toBe(true);
  });
});
