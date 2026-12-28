import { Component, computed, effect, inject, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { DEFAULT_LOCALES } from '../../core/constants/app.constants';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { getGoalLabelKey, getGoalRecommendations } from '../../core/learning/goal-matching';
import { learningDay } from '../../core/learning/learning-day';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { ProfileApiService } from '../../core/profile/profile-api.service';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { UiBadge, UiCard, UiIcon, UiLink, UiStatCard, UiStateBox } from '../../shared/ui';
import { DashboardMistakesCard } from './components/dashboard-mistakes-card';
import { DashboardContinue } from './components/dashboard-continue';
import { DashboardGoal } from './components/dashboard-goal';
import { DashboardWeek } from './components/dashboard-week';
import { DashboardPlan } from './components/dashboard-plan';

@Component({
  selector: 'll-student-dashboard-page',
  imports: [DashboardMistakesCard, DashboardContinue, DashboardGoal, DashboardWeek, DashboardPlan,
    RouterLink, TranslatePipe, UiBadge, UiCard, UiIcon, UiLink, UiStatCard, UiStateBox],
  templateUrl: './student-dashboard-page.html',
})
export class StudentDashboardPage {
  protected readonly session = inject(SessionStore);
  protected readonly progressStore = inject(StudentProgressStore);
  protected readonly offlineStorage = inject(OfflineStorageService);
  private readonly profileApi = inject(ProfileApiService);
  private readonly day = learningDay();
  protected readonly profile = rxResource({
    params: () => this.session.isAuthenticated() ? this.session.learningContext() ?? undefined : undefined,
    stream: () => this.profileApi.getProfile(),
  });
  protected readonly activeGoals = computed(() => this.profile.hasValue() ? this.profile.value().activeLanguageProfile?.goals ?? [] : []);
  protected readonly goalRecommendations = computed(() => getGoalRecommendations(this.activeGoals()));
  protected readonly unlockedGoalRecommendations = computed(() =>
    this.goalRecommendations().filter((rec) => this.session.hasEntitlement(rec.requiredEntitlement)),
  );
  protected readonly goalLabelKey = getGoalLabelKey;

  protected readonly displayName = computed(() => this.session.user()?.displayName ?? 'LangLab');
  protected readonly activeLanguage = computed(() => this.session.user()?.activeTargetLanguage ?? DEFAULT_LOCALES.defaultTarget);

  constructor() {
    effect(() => {
      const current = this.session.learningContext();
      this.day();
      if (current) untracked(() => void this.progressStore.loadDashboard(current.language));
    });
  }
}
