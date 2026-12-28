import { Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { learningDay } from '../../core/learning/learning-day';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { AchievementsApiService, DailyChallengeDto, UserAchievementDto } from '../../core/learning/achievements-api.service';
import { SessionStore } from '../../core/session/session.store';
import { UiBadge, UiIcon, type UiIconName, UiPageHeader, UiStateBox } from '../../shared/ui';

type AchievementFilter = 'all' | 'progress' | 'consistency' | 'mastery' | 'vocabulary' | 'practice';

const CATEGORY_ICONS: Readonly<Record<string, UiIconName>> = {
  progress: 'book-open',
  consistency: 'flame',
  mastery: 'trophy',
  vocabulary: 'layers',
  practice: 'target',
};

@Component({
  selector: 'll-achievements-page',
  imports: [TranslatePipe, UiBadge, UiIcon, UiPageHeader, UiStateBox],
  templateUrl: './achievements-page.html',
})
export class AchievementsPage {
  private readonly sessionStore = inject(SessionStore);
  private readonly i18n = inject(I18nStore);
  private readonly achievementsApi = inject(AchievementsApiService);
  private readonly day = learningDay();
  private readonly params = computed(() => ({
    language: this.sessionStore.user()?.activeTargetLanguage, session: this.sessionStore.sessionGeneration(), day: this.day(),
  }));
  protected readonly awards = rxResource({
    params: this.params, stream: ({ params }) => this.achievementsApi.getAchievements(params.language),
  });
  protected readonly daily = rxResource({
    params: this.params, stream: ({ params }) => this.achievementsApi.getTodayChallenges(params.language),
  });
  protected readonly selectedCategory = signal<AchievementFilter>('all');
  protected readonly overview = computed(() => this.awards.hasValue() ? this.awards.value() : null);
  protected readonly todayChallenges = computed(() => this.daily.hasValue() ? this.daily.value() : null);

  protected readonly isEnglish = computed(() => this.i18n.locale() === 'en');

  protected readonly categories: readonly { readonly id: AchievementFilter; readonly labelKey: string }[] = [
    { id: 'all', labelKey: 'common.all' },
    { id: 'progress', labelKey: 'achievements.catLearning' },
    { id: 'consistency', labelKey: 'achievements.catStreaks' },
    { id: 'mastery', labelKey: 'achievements.catCourses' },
    { id: 'vocabulary', labelKey: 'nav.vocabulary' },
    { id: 'practice', labelKey: 'nav.practice' },
  ];

  protected readonly achievements = computed<readonly UserAchievementDto[]>(
    () => this.overview()?.achievements ?? [],
  );

  protected readonly filteredAchievements = computed<readonly UserAchievementDto[]>(() => {
    const cat = this.selectedCategory();
    const all = this.achievements();
    return cat === 'all' ? all : all.filter((a) => a.category === cat);
  });

  protected readonly challenges = computed<readonly DailyChallengeDto[]>(
    () => this.todayChallenges()?.challenges ?? [],
  );

  protected readonly unlockedCount = computed(() => this.overview()?.unlockedCount ?? 0);
  protected readonly inProgressCount = computed(() => {
    const ov = this.overview();
    return ov ? Math.max(0, ov.totalCount - ov.unlockedCount) : 0;
  });

  protected readonly levelProgressPercent = computed(() => {
    const ov = this.overview();
    if (!ov || ov.levelXpTarget <= 0) return 0;
    return Math.min(100, Math.round((ov.levelXpProgress / ov.levelXpTarget) * 100));
  });

  protected badgeIcon(category: string): UiIconName {
    return CATEGORY_ICONS[category] ?? 'trophy';
  }
}
