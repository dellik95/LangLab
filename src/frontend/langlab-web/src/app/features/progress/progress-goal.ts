import { Component, computed, input } from '@angular/core';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import type { StudentProgressOverviewDto } from '../../core/progress/progress.models';
import { formatXpCount } from '../../core/progress/student-progress.store';
import { UiCard, UiBadge, UiIcon, UiProgressBar, UiProgressRing } from '../../shared/ui';

@Component({
  selector: 'll-progress-goal',
  imports: [TranslatePipe, UiCard, UiBadge, UiIcon, UiProgressBar, UiProgressRing],
  host: { class: 'contents' },
  templateUrl: './progress-goal.html',
})
export class ProgressGoal {
  readonly overview = input.required<StudentProgressOverviewDto>();
  protected readonly formattedPeriodXp = computed(() =>
    formatXpCount(this.overview().xpInPeriod ?? 0),
  );

  protected readonly dailyGoalPercent = computed(() => {
    const rewards = this.overview().rewards;
    if (!rewards || rewards.dailyGoalMinutes <= 0) {
      return 0;
    }
    return Math.min(100, Math.round((rewards.todayStudyMinutes / rewards.dailyGoalMinutes) * 100));
  });

  protected readonly freezeProgressPercent = computed(() => {
    const rewards = this.overview().rewards;
    if (!rewards || rewards.weeklyDaysForFreeze <= 0) {
      return 0;
    }
    return Math.min(100, Math.round((rewards.weeklyActiveDays / rewards.weeklyDaysForFreeze) * 100));
  });

}
