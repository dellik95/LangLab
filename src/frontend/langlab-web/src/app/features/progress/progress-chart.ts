import { Component, computed, input } from '@angular/core';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import type { StudentProgressOverviewDto, WeeklyActivityDayDto } from '../../core/progress/progress.models';
import { formatXpCount } from '../../core/progress/student-progress.store';
import { UiCard, UiBadge } from '../../shared/ui';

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
  selector: 'll-progress-chart',
  imports: [TranslatePipe, UiCard, UiBadge],
  host: { class: 'contents' },
  templateUrl: './progress-chart.html',
})
export class ProgressChart {
  readonly overview = input.required<StudentProgressOverviewDto>();
  protected readonly chartWidth = CHART_WIDTH;
  protected readonly chartHeight = CHART_HEIGHT;
  protected readonly chartBaseY = CHART_HEIGHT - CHART_PAD_BOTTOM;

  protected readonly formattedPeriodXp = computed(() =>
    formatXpCount(this.overview().xpInPeriod ?? 0),
  );

  protected readonly chartPoints = computed<readonly ChartPoint[]>(() => {
    const series: readonly WeeklyActivityDayDto[] = this.overview().activitySeries ?? [];
    if (series.length === 0) {
      return [];
    }

    const usableWidth = CHART_WIDTH - CHART_PAD_X * 2;
    const usableHeight = CHART_HEIGHT - CHART_PAD_TOP - CHART_PAD_BOTTOM;
    const goalPoints = Math.max(10, this.overview().rewards?.dailyGoalPoints ?? 50);
    const maxVal = Math.max(goalPoints, ...series.map((d) => d.xpEarned));
    const labelStep = series.length <= 7 ? 1 : Math.ceil(series.length / 6);

    return series.map((day, idx) => {
      const value = day.xpEarned;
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

}
