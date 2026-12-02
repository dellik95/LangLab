import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { WeeklyActivityDayDto } from '../../core/progress/progress.models';
import { formatXpCount, StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { UiBadge, UiCard, UiLink, UiStatCard } from '../../shared/ui';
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
  imports: [DashboardMistakesCard, NgOptimizedImage, RouterLink, TranslatePipe, UiBadge, UiCard, UiLink, UiStatCard],
  templateUrl: './student-dashboard-page.html',
})
export class StudentDashboardPage implements OnInit {
  protected readonly session = inject(SessionStore);
  protected readonly progressStore = inject(StudentProgressStore);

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
  }
}
