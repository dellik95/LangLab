import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { rxResource } from '@angular/core/rxjs-interop';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { ProgressApiService } from '../../core/progress/progress-api.service';
import { formatXpCount } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import {
  UiBadge,
  UiCard,
  UiIcon,
  UiIconName,
  UiLink,
  UiPageHeader,
  UiProgressBar,
  UiProgressRing,
  UiStatCard,
  UiStateBox,
  UiTabItem,
  UiTabs,
} from '../../shared/ui';

import { ProgressChart } from './progress-chart';
import { ProgressGoal } from './progress-goal';
import { learningDay } from '../../core/learning/learning-day';

@Component({
  selector: 'll-progress-page',
  imports: [
    DatePipe, ProgressChart, ProgressGoal,
    RouterLink,
    TranslatePipe,
    UiBadge,
    UiCard,
    UiIcon,
    UiLink,
    UiPageHeader,
    UiProgressBar,
    UiProgressRing,
    UiStatCard,
    UiStateBox,
    UiTabs,
  ],
  templateUrl: './progress-page.html',
})
export class ProgressPage {
  private readonly progressApi = inject(ProgressApiService);
  private readonly sessionStore = inject(SessionStore);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;

  protected readonly periodDays = signal<7 | 30>(7);
  protected readonly activeTab = signal<string>('overview');
  protected readonly progressTabs = computed<readonly UiTabItem[]>(() => [
    { id: 'overview', iconName: 'bar-chart', label: this.i18n.translate('progress.tabOverview') },
    { id: 'skills', iconName: 'target', label: this.i18n.translate('progress.tabSkills') },
    { id: 'courses', iconName: 'book', label: this.i18n.translate('progress.tabCourses') },
  ]);
  private readonly day = learningDay();
  protected readonly activeLanguage = computed(
    () => this.sessionStore.user()?.activeTargetLanguage ?? 'es',
  );

  protected readonly overviewResource = rxResource({
    params: () => ({ period: this.periodDays(), language: this.activeLanguage(), day: this.day(), generation: this.sessionStore.sessionGeneration() }),
    stream: ({ params }) => this.progressApi.getProgressOverview(params.period, params.language),
  });

  protected readonly overview = computed(() => this.overviewResource.hasValue() ? this.overviewResource.value() : null);
  protected readonly formattedTotalXp = computed(() =>
    formatXpCount(this.overview()?.rewards.totalXp ?? 0),
  );
  protected setPeriod(days: 7 | 30): void {
    this.periodDays.set(days);
  }

  protected skillColorClass(skillKey: string): string {
    switch (skillKey) {
      case 'reading':
        return 'bg-[#C84B24]';
      case 'writing':
        return 'bg-[#E11D48]';
      case 'grammar':
        return 'bg-[#0284C7]';
      case 'vocabulary':
        return 'bg-[#D97706]';
      case 'listening':
        return 'bg-[#16A34A]';
      default:
        return 'bg-[#EA580C]';
    }
  }

  protected skillIcon(skillKey: string): UiIconName {
    switch (skillKey) {
      case 'reading':
        return 'book-open';
      case 'writing':
        return 'edit';
      case 'grammar':
        return 'layers';
      case 'vocabulary':
        return 'book';
      case 'listening':
        return 'activity';
      default:
        return 'target';
    }
  }

  protected activityKindKey(kind: string): string {
    switch (kind) {
      case 'LessonCompleted':
        return 'progress.activityLessonCompleted';
      case 'PracticeCompleted':
        return 'progress.activityPracticeCompleted';
      case 'SrsSessionCompleted':
        return 'progress.activitySrsSessionCompleted';
      case 'DailyGoalMet':
        return 'progress.activityDailyGoalMet';
      default:
        return 'progress.activityLessonStudy';
    }
  }
}
