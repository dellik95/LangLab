import { Component, computed, inject } from '@angular/core';
import { StudentProgressStore, formatXpCount } from '../../../core/progress/student-progress.store';
import type { WeeklyActivityDayDto } from '../../../core/progress/progress.models';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiCard, UiLink, UiBadge, UiIcon } from '../../../shared/ui';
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
  selector: 'll-dashboard-week',
  imports: [TranslatePipe, UiCard, UiLink, UiBadge, UiIcon],
  host: { class: 'contents' },
  templateUrl: './dashboard-week.html',
})
export class DashboardWeek {
  protected readonly progressStore = inject(StudentProgressStore);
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

}
