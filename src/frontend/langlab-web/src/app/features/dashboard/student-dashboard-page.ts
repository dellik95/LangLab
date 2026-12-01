import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { UiBadge, UiCard, UiLink, UiStatCard } from '../../shared/ui';

interface ActivityBar {
  readonly day: string;
  readonly percent: number;
  readonly active?: boolean;
}

const WEEKLY_BARS: readonly ActivityBar[] = [
  { day: 'Mon', percent: 38 },
  { day: 'Tue', percent: 68 },
  { day: 'Wed', percent: 50 },
  { day: 'Thu', percent: 75 },
  { day: 'Fri', percent: 100, active: true },
  { day: 'Sat', percent: 42 },
  { day: 'Sun', percent: 26 },
];

@Component({
  selector: 'll-student-dashboard-page',
  imports: [NgOptimizedImage, RouterLink, TranslatePipe, UiBadge, UiCard, UiLink, UiStatCard],
  templateUrl: './student-dashboard-page.html',
})
export class StudentDashboardPage {
  private readonly session = inject(SessionStore);
  protected readonly displayName = computed(() => this.session.user()?.displayName ?? 'LangLab');
  protected readonly activeLanguage = computed(() => this.session.user()?.activeTargetLanguage ?? 'es');
  protected readonly weeklyBars = WEEKLY_BARS;
}
