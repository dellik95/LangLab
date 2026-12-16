import { DatePipe } from '@angular/common';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { ProgressApiService } from '../../core/progress/progress-api.service';
import { WeeklyActivityDayDto } from '../../core/progress/progress.models';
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

interface ChartPoint {
  readonly x: number;
  readonly y: number;
  readonly date: string;
  readonly dayKey: string;
  readonly xpEarned: number;
  readonly studyMinutes: number;
  readonly lessonsCompleted: number;
  readonly showLabel: boolean;
}

const CHART_WIDTH = 560;
const CHART_HEIGHT = 176;
const CHART_PAD_X = 24;
const CHART_PAD_TOP = 18;
const CHART_PAD_BOTTOM = 28;

@Component({
  selector: 'll-progress-page',
  imports: [
    DatePipe,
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
  protected readonly chartWidth = CHART_WIDTH;
  protected readonly chartHeight = CHART_HEIGHT;
  protected readonly chartBaseY = CHART_HEIGHT - CHART_PAD_BOTTOM;

  protected readonly activeLanguage = computed(
    () => this.sessionStore.user()?.activeTargetLanguage ?? 'es',
  );

  protected readonly overviewResource = resource({
    params: () => ({ period: this.periodDays(), language: this.activeLanguage() }),
    loader: ({ params }) =>
      firstValueFrom(this.progressApi.getProgressOverview(params.period, params.language)),
  });

  protected readonly overview = computed(() => this.overviewResource.value() ?? null);
  protected readonly formattedTotalXp = computed(() =>
    formatXpCount(this.overview()?.rewards.totalXp ?? 0),
  );
  protected readonly formattedPeriodXp = computed(() =>
    formatXpCount(this.overview()?.xpInPeriod ?? 0),
  );

  protected readonly dailyGoalPercent = computed(() => {
    const rewards = this.overview()?.rewards;
    if (!rewards || rewards.dailyGoalMinutes <= 0) {
      return 0;
    }
    return Math.min(100, Math.round((rewards.todayStudyMinutes / rewards.dailyGoalMinutes) * 100));
  });

  protected readonly freezeProgressPercent = computed(() => {
    const rewards = this.overview()?.rewards;
    if (!rewards || rewards.weeklyDaysForFreeze <= 0) {
      return 0;
    }
    return Math.min(100, Math.round((rewards.weeklyActiveDays / rewards.weeklyDaysForFreeze) * 100));
  });

  protected readonly chartPoints = computed<readonly ChartPoint[]>(() => {
    const series: readonly WeeklyActivityDayDto[] = this.overview()?.activitySeries ?? [];
    if (series.length === 0) {
      return [];
    }

    const usableWidth = CHART_WIDTH - CHART_PAD_X * 2;
    const usableHeight = CHART_HEIGHT - CHART_PAD_TOP - CHART_PAD_BOTTOM;
    const maxVal = Math.max(10, ...series.map((d) => Math.max(d.xpEarned, d.studyMinutes * 2)));
    const labelStep = series.length <= 7 ? 1 : Math.ceil(series.length / 6);

    return series.map((day, idx) => {
      const value = Math.max(day.xpEarned, day.studyMinutes * 2);
      const ratio = series.length === 1 ? 0.5 : idx / (series.length - 1);
      const x = Math.round(CHART_PAD_X + ratio * usableWidth);
      const y = Math.round(CHART_PAD_TOP + usableHeight * (1 - value / maxVal));
      return {
        x,
        y,
        date: day.date,
        dayKey: day.dayKey,
        xpEarned: day.xpEarned,
        studyMinutes: day.studyMinutes,
        lessonsCompleted: day.lessonsCompleted,
        showLabel: idx === 0 || idx === series.length - 1 || idx % labelStep === 0,
      };
    });
  });

  protected readonly linePath = computed(() => {
    const pts = this.chartPoints();
    if (pts.length === 0) {
      return '';
    }
    return pts.map((p, i) => `${i === 0 ? 'M' : 'L'} ${p.x} ${p.y}`).join(' ');
  });

  protected readonly areaPath = computed(() => {
    const pts = this.chartPoints();
    if (pts.length === 0) {
      return '';
    }
    const baseY = this.chartBaseY;
    const first = pts[0];
    const last = pts[pts.length - 1];
    return `${this.linePath()} L ${last.x} ${baseY} L ${first.x} ${baseY} Z`;
  });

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
      case 'DailyGoalMet':
        return 'progress.activityDailyGoalMet';
      default:
        return 'progress.activityLessonStudy';
    }
  }
}
