import { Component } from '@angular/core';
import { RouterLink, Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { LessonPlayerPage } from '../../features/lesson-player/lesson-player-page';
import { OnboardingPage } from '../../features/onboarding/onboarding-page';
import { ProfilePage } from '../../features/profile/profile-page';
import { UiCard } from '../../shared/ui';
import { StudentShell } from './student-shell';

@Component({
  selector: 'll-student-dashboard-page',
  imports: [RouterLink, TranslatePipe, UiCard],
  template: `
    <section class="space-y-6">
      <h1 class="text-2xl font-bold text-[var(--color-text-primary)]">{{ 'nav.dashboard' | t }}</h1>
      <div class="grid gap-4 md:grid-cols-2">
        <ll-card>
          <div class="space-y-3">
            <h2 class="text-lg font-semibold">{{ 'catalog.title' | t }}</h2>
            <p class="text-sm text-[var(--color-text-secondary)]">{{ 'catalog.subtitle' | t }}</p>
            <a
              routerLink="/courses"
              class="inline-flex rounded-lg bg-[var(--color-primary)] px-4 py-2 text-sm font-semibold text-white hover:opacity-95"
            >
              {{ 'landing.secondaryCta' | t }}
            </a>
          </div>
        </ll-card>
        <ll-card>
          <div class="space-y-3">
            <h2 class="text-lg font-semibold">{{ 'onboarding.title' | t }}</h2>
            <p class="text-sm text-[var(--color-text-secondary)]">{{ 'landing.feature2Desc' | t }}</p>
            <a
              routerLink="/app/onboarding"
              class="inline-flex rounded-lg border border-[var(--color-border)] px-4 py-2 text-sm font-semibold hover:bg-[var(--color-surface-canvas)]"
            >
              {{ 'nav.profile' | t }}
            </a>
          </div>
        </ll-card>
      </div>
    </section>
  `,
})
class StudentDashboardPage {}

export const STUDENT_ROUTES: Routes = [
  {
    path: APP_ROUTES.root,
    component: StudentShell,
    children: [
      {
        path: APP_ROUTES.root,
        component: StudentDashboardPage,
      },
      {
        path: APP_ROUTES.onboarding,
        component: OnboardingPage,
      },
      {
        path: APP_ROUTES.profile,
        component: ProfilePage,
      },
      {
        path: 'lessons/:id',
        component: LessonPlayerPage,
      },
    ],
  },
];
