import { Component, computed, inject } from '@angular/core';
import { StudentProgressStore } from '../../../core/progress/student-progress.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiStatCard, UiIcon, UiProgressBar } from '../../../shared/ui';

@Component({
  selector: 'll-dashboard-goal',
  imports: [TranslatePipe, UiStatCard, UiIcon, UiProgressBar],
  host: { class: 'contents' },
  templateUrl: './dashboard-goal.html',
})
export class DashboardGoal {
  protected readonly progressStore = inject(StudentProgressStore);
  protected readonly percent = computed(() => {
    const goal = this.progressStore.dailyGoalMinutes();
    return goal > 0 ? Math.min(100, Math.round(100 * this.progressStore.todayStudyMinutes() / goal)) : 0;
  });

}
