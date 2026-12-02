import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import { UiBadge } from '../../shared/ui';

type AchievementCategory = 'all' | 'learning' | 'streaks' | 'courses' | 'special';

export interface AchievementItem {
  readonly id: string;
  readonly category: Exclude<AchievementCategory, 'all'>;
  readonly icon: string;
  readonly iconBgClass: string;
  readonly titleKey: string;
  readonly descKey: string;
  readonly current: number;
  readonly target: number;
  readonly rare: boolean;
  readonly unlocked: boolean;
  readonly percent: number;
}

@Component({
  selector: 'll-achievements-page',
  imports: [TranslatePipe, UiBadge],
  templateUrl: './achievements-page.html',
})
export class AchievementsPage implements OnInit {
  private readonly sessionStore = inject(SessionStore);
  private readonly vocabApi = inject(VocabularyApiService);
  protected readonly progressStore = inject(StudentProgressStore);

  protected readonly selectedCategory = signal<AchievementCategory>('all');
  protected readonly totalWords = signal(0);
  protected readonly masteredWords = signal(0);

  protected readonly categories: readonly { readonly id: AchievementCategory; readonly labelKey: string }[] = [
    { id: 'all', labelKey: 'common.all' },
    { id: 'learning', labelKey: 'achievements.catLearning' },
    { id: 'streaks', labelKey: 'achievements.catStreaks' },
    { id: 'courses', labelKey: 'achievements.catCourses' },
    { id: 'special', labelKey: 'achievements.catSpecial' },
  ];

  protected readonly allAchievements = computed<readonly AchievementItem[]>(() => {
    const lessons = this.progressStore.completedLessonsCount();
    const bestStreak = Math.max(this.progressStore.currentStreak(), this.progressStore.longestStreak());
    const xp = this.progressStore.totalXp();
    const words = this.totalWords();
    const mastered = this.masteredWords();
    const completedCourses = this.progressStore
      .activeCourses()
      .filter((c) => c.progressPercent >= 100).length;

    const specs: {
      id: string;
      category: Exclude<AchievementCategory, 'all'>;
      icon: string;
      iconBgClass: string;
      titleKey: string;
      descKey: string;
      current: number;
      target: number;
      rare: boolean;
    }[] = [
      {
        id: 'first-lesson',
        category: 'learning',
        icon: '✓',
        iconBgClass: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
        titleKey: 'achievements.firstLessonTitle',
        descKey: 'achievements.firstLessonDesc',
        current: lessons,
        target: 1,
        rare: false,
      },
      {
        id: 'streak-7',
        category: 'streaks',
        icon: '🔥',
        iconBgClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
        titleKey: 'achievements.streak7Title',
        descKey: 'achievements.streak7Desc',
        current: bestStreak,
        target: 7,
        rare: false,
      },
      {
        id: 'lessons-10',
        category: 'courses',
        icon: '🛡️',
        iconBgClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
        titleKey: 'achievements.lessons10Title',
        descKey: 'achievements.lessons10Desc',
        current: lessons,
        target: 10,
        rare: false,
      },
      {
        id: 'vocab-50',
        category: 'learning',
        icon: '🏅',
        iconBgClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
        titleKey: 'achievements.vocabProTitle',
        descKey: 'achievements.vocabProDesc',
        current: words,
        target: 50,
        rare: false,
      },
      {
        id: 'xp-500',
        category: 'learning',
        icon: '⚡',
        iconBgClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]',
        titleKey: 'achievements.xp500Title',
        descKey: 'achievements.xp500Desc',
        current: xp,
        target: 500,
        rare: false,
      },
      {
        id: 'mastered-25',
        category: 'special',
        icon: '⭐',
        iconBgClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]',
        titleKey: 'achievements.mastered25Title',
        descKey: 'achievements.mastered25Desc',
        current: mastered,
        target: 25,
        rare: true,
      },
      {
        id: 'course-finisher',
        category: 'courses',
        icon: '🎓',
        iconBgClass: 'bg-[var(--color-pastel-sky)] text-[var(--color-text-primary)]',
        titleKey: 'achievements.courseFinisherTitle',
        descKey: 'achievements.courseFinisherDesc',
        current: completedCourses,
        target: 1,
        rare: true,
      },
      {
        id: 'streak-30',
        category: 'streaks',
        icon: '👑',
        iconBgClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
        titleKey: 'achievements.streak30Title',
        descKey: 'achievements.streak30Desc',
        current: bestStreak,
        target: 30,
        rare: true,
      },
      {
        id: 'xp-2000',
        category: 'special',
        icon: '💎',
        iconBgClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]',
        titleKey: 'achievements.xp2000Title',
        descKey: 'achievements.xp2000Desc',
        current: xp,
        target: 2000,
        rare: true,
      },
    ];

    return specs.map((s) => {
      const clamped = Math.min(s.current, s.target);
      const unlocked = s.current >= s.target;
      const percent = Math.min(100, Math.round((clamped / s.target) * 100));
      return { ...s, current: clamped, unlocked, percent };
    });
  });

  protected readonly filteredAchievements = computed(() => {
    const cat = this.selectedCategory();
    const all = this.allAchievements();
    return cat === 'all' ? all : all.filter((a) => a.category === cat);
  });

  protected readonly unlockedCount = computed(
    () => this.allAchievements().filter((a) => a.unlocked).length,
  );

  protected readonly inProgressCount = computed(
    () => this.allAchievements().filter((a) => !a.unlocked).length,
  );

  protected readonly rareUnlockedCount = computed(
    () => this.allAchievements().filter((a) => a.rare && a.unlocked).length,
  );

  ngOnInit(): void {
    const lang = this.sessionStore.user()?.activeTargetLanguage ?? 'es';
    void this.progressStore.loadDashboard(lang);
    void this.loadVocabularyCounts(lang);
  }

  private async loadVocabularyCounts(lang: string): Promise<void> {
    try {
      const dict = await firstValueFrom(
        this.vocabApi.getDictionary({
          language: lang,
          q: null,
          level: null,
          status: null,
          favoritesOnly: false,
        }),
      );
      this.totalWords.set(dict.summary.totalWords);
      this.masteredWords.set(dict.summary.masteredCount);
    } catch {
      // Optional enrichment when dictionary is empty or offline
    }
  }
}
