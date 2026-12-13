import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../../core/ai/ai-api.service';
import { StudyPlanDto, StudyPlanItemDto } from '../../core/ai/ai.models';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { getGoalLabelKey, getGoalRecommendations } from '../../core/learning/goal-matching';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { ProfileApiService } from '../../core/profile/profile-api.service';
import { WeeklyActivityDayDto } from '../../core/progress/progress.models';
import { formatXpCount, StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import { UiBadge, UiCard, UiCheckbox, UiIcon, UiLink, UiStatCard } from '../../shared/ui';
import { DashboardMistakesCard } from './components/dashboard-mistakes-card';

interface ActivityBarView {
  readonly date: string;
  readonly dayKey: string;
  readonly heightPercent: number;
  readonly xpEarned: number;
  readonly studyMinutes: number;
  readonly lessonsCompleted: number;
  readonly goalMet: boolean;
  readonly isToday: boolean;
  readonly hasActivity: boolean;
}

@Component({
  selector: 'll-student-dashboard-page',
  imports: [DashboardMistakesCard, NgOptimizedImage, RouterLink, ThemeImagePipe, TranslatePipe, UiBadge, UiCard, UiCheckbox, UiIcon, UiLink, UiStatCard],
  templateUrl: './student-dashboard-page.html',
})
export class StudentDashboardPage implements OnInit {
  protected readonly session = inject(SessionStore);
  protected readonly progressStore = inject(StudentProgressStore);
  protected readonly offlineStorage = inject(OfflineStorageService);
  private readonly aiApi = inject(AiApiService);
  private readonly profileApi = inject(ProfileApiService);

  protected readonly activeStudyPlan = signal<StudyPlanDto | null>(null);
  protected readonly togglingPlanItemId = signal<string | null>(null);
  protected readonly activeGoals = signal<readonly string[]>([]);
  protected readonly goalRecommendations = computed(() => getGoalRecommendations(this.activeGoals()));
  protected readonly goalLabelKey = getGoalLabelKey;

  protected readonly todayStudyPlanItems = computed<readonly StudyPlanItemDto[]>(() => {
    const plan = this.activeStudyPlan();
    if (!plan || plan.items.length === 0) return [];
    const todayIso = new Date().toISOString().slice(0, 10);
    const todayMatches = plan.items.filter((i) => i.scheduledDate.startsWith(todayIso));
    return todayMatches.length > 0 ? todayMatches : plan.items.filter((i) => !i.isCompleted).slice(0, 3);
  });

  protected readonly displayName = computed(() => this.session.user()?.displayName ?? 'LangLab');
  protected readonly activeLanguage = computed(() => this.session.user()?.activeTargetLanguage ?? 'es');

  protected readonly weeklyXpTotal = computed(() =>
    formatXpCount(this.progressStore.weeklyActivity().reduce((sum, day) => sum + day.xpEarned, 0)),
  );

  protected readonly weeklyBars = computed<readonly ActivityBarView[]>(() => {
    const days: readonly WeeklyActivityDayDto[] = this.progressStore.weeklyActivity();
    if (days.length === 0) {
      return [];
    }

    const maxScore = Math.max(
      1,
      ...days.map((d) => Math.max(d.xpEarned, d.studyMinutes * 2, d.lessonsCompleted * 20)),
    );

    return days.map((day, index) => {
      const score = Math.max(day.xpEarned, day.studyMinutes * 2, day.lessonsCompleted * 20);
      const hasActivity = score > 0;
      const heightPercent = hasActivity ? Math.max(16, Math.round((score / maxScore) * 100)) : 8;
      return {
        date: day.date,
        dayKey: day.dayKey,
        heightPercent,
        xpEarned: day.xpEarned,
        studyMinutes: day.studyMinutes,
        lessonsCompleted: day.lessonsCompleted,
        goalMet: day.goalMet,
        isToday: index === days.length - 1,
        hasActivity,
      };
    });
  });

  protected readonly continueRoute = computed<readonly string[]>(() => {
    const rec = this.progressStore.continueLearning();
    return rec ? ['/app/lessons', rec.lessonId] : ['/app/courses'];
  });

  ngOnInit(): void {
    void this.progressStore.loadDashboard(this.activeLanguage());
    void this.loadActiveStudyPlan();
    void this.loadActiveGoals();
  }

  private async loadActiveGoals(): Promise<void> {
    if (!this.session.isAuthenticated()) return;
    try {
      const profile = await firstValueFrom(this.profileApi.getProfile());
      this.activeGoals.set(profile.activeLanguageProfile?.goals ?? []);
    } catch {
      this.activeGoals.set([]);
    }
  }

  private async loadActiveStudyPlan(): Promise<void> {
    if (!this.session.isAuthenticated()) return;
    try {
      const overview = await firstValueFrom(this.aiApi.getCurrentStudyPlan(this.activeLanguage()));
      this.activeStudyPlan.set(overview.activePlan ?? null);
    } catch {
      this.activeStudyPlan.set(null);
    }
  }

  protected async togglePlanItem(item: StudyPlanItemDto): Promise<void> {
    this.togglingPlanItemId.set(item.id);
    try {
      const updated = await firstValueFrom(this.aiApi.toggleStudyPlanItem(item.id));
      this.activeStudyPlan.update((plan) =>
        plan
          ? {
              ...plan,
              items: plan.items.map((i) => (i.id === updated.id ? updated : i)),
            }
          : null,
      );
    } finally {
      this.togglingPlanItemId.set(null);
    }
  }
}
