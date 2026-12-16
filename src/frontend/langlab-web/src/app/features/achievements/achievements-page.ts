import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { AchievementsApiService, AchievementsOverviewDto, DailyChallengeDto, TodayChallengesDto, UserAchievementDto } from '../../core/learning/achievements-api.service';
import { SessionStore } from '../../core/session/session.store';
import { UiBadge, UiIcon, UiPageHeader, UiStateBox } from '../../shared/ui';

type AchievementFilter = 'all' | 'progress' | 'consistency' | 'mastery' | 'vocabulary' | 'practice';

@Component({
  selector: 'll-achievements-page',
  imports: [TranslatePipe, UiBadge, UiIcon, UiPageHeader, UiStateBox],
  templateUrl: './achievements-page.html',
})
export class AchievementsPage implements OnInit {
  private readonly sessionStore = inject(SessionStore);
  private readonly i18n = inject(I18nStore);
  private readonly achievementsApi = inject(AchievementsApiService, { optional: true });

  protected readonly loading = signal(false);
  protected readonly selectedCategory = signal<AchievementFilter>('all');
  protected readonly overview = signal<AchievementsOverviewDto | null>(null);
  protected readonly todayChallenges = signal<TodayChallengesDto | null>(null);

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

  ngOnInit(): void {
    if (this.achievementsApi) {
      void this.loadGamification();
    }
  }

  private async loadGamification(): Promise<void> {
    if (!this.achievementsApi) return;
    this.loading.set(true);
    try {
      const lang = this.sessionStore.user()?.activeTargetLanguage ?? 'es';
      const [ach, chal] = await Promise.all([
        firstValueFrom(this.achievementsApi.getAchievements(lang)),
        firstValueFrom(this.achievementsApi.getTodayChallenges(lang)),
      ]);
      this.overview.set(ach);
      this.todayChallenges.set(chal);
    } catch {
      // Non-blocking fallback
    } finally {
      this.loading.set(false);
    }
  }
}
