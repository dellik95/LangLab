import { Component, computed, inject } from '@angular/core';
import { RouterLink, Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { LessonPlayerPage } from '../../features/lesson-player/lesson-player-page';
import { OnboardingPage } from '../../features/onboarding/onboarding-page';
import { ProfilePage } from '../../features/profile/profile-page';
import { UiBadge, UiCard } from '../../shared/ui';
import { StudentShell } from './student-shell';

@Component({
  selector: 'll-student-dashboard-page',
  imports: [RouterLink, TranslatePipe, UiBadge, UiCard],
  template: `
    <section class="space-y-6">
      <header class="flex flex-wrap items-center justify-between gap-4">
        <div class="space-y-1">
          <h1 class="text-2xl sm:text-3xl font-extrabold tracking-tight text-[var(--color-text-primary)]">
            <span lang="es">¡Hola</span>, {{ displayName() }}!
          </h1>
          <p class="text-sm text-[var(--color-text-secondary)]">
            {{ 'catalog.subtitle' | t }}
          </p>
        </div>

        <div class="inline-flex items-center gap-2.5 rounded-2xl bg-[var(--color-accent-warm-soft)] px-4 py-2.5 border border-[var(--color-accent-warm)]/30">
          <span class="text-lg" aria-hidden="true">🔥</span>
          <div class="leading-tight">
            <div class="text-sm font-extrabold text-amber-900">
              {{ activeLanguage().toUpperCase() }}
            </div>
            <div class="text-xs text-amber-800">{{ 'profile.activeLanguage' | t }}</div>
          </div>
        </div>
      </header>

      <div class="grid gap-4 sm:grid-cols-3">
        <ll-card>
          <div class="text-2xl font-extrabold text-[var(--color-text-primary)]">A1–C2</div>
          <div class="text-xs text-[var(--color-text-secondary)] mt-1">{{ 'profile.level' | t }}</div>
        </ll-card>
        <ll-card>
          <div class="text-2xl font-extrabold text-[var(--color-text-primary)]">15 min</div>
          <div class="text-xs text-[var(--color-text-secondary)] mt-1">{{ 'profile.dailyMinutes' | t }}</div>
        </ll-card>
        <ll-card>
          <div class="flex items-center gap-2">
            <ll-badge tone="warm">{{ activeLanguage().toUpperCase() }}</ll-badge>
            <ll-badge tone="primary">UK / EN</ll-badge>
          </div>
          <div class="text-xs text-[var(--color-text-secondary)] mt-2">{{ 'profile.uiLocale' | t }}</div>
        </ll-card>
      </div>

      <div class="relative overflow-hidden rounded-3xl bg-gradient-to-r from-[#5B50E8] via-[#6C5CE7] to-[#7C3AED] p-6 sm:p-8 text-white shadow-md">
        <div class="max-w-xl space-y-4">
          <span class="inline-block rounded-full bg-white/15 px-3 py-1 text-xs font-semibold">
            {{ 'nav.dashboard' | t }}
          </span>
          <h2 class="text-2xl sm:text-3xl font-extrabold tracking-tight">
            {{ 'catalog.title' | t }}
          </h2>
          <p class="text-sm text-indigo-100 leading-relaxed">
            {{ 'landing.feature1Desc' | t }}
          </p>
          <div class="pt-1">
            <a
              routerLink="/courses"
              class="inline-flex items-center gap-2 rounded-xl bg-white px-5 py-2.5 text-sm font-bold text-[#493FD4] shadow-sm hover:bg-indigo-50 transition-colors"
            >
              <span>{{ 'landing.secondaryCta' | t }}</span>
              <span aria-hidden="true">→</span>
            </a>
          </div>
        </div>
      </div>

      <div class="grid gap-4 md:grid-cols-3">
        <a
          routerLink="/courses"
          class="group rounded-2xl border border-[var(--color-border)] bg-[#EFEFFF]/60 dark:bg-[var(--color-surface-card)] p-5 hover:border-[var(--color-primary)] transition-colors space-y-2"
        >
          <div class="text-base font-bold text-[var(--color-text-primary)] group-hover:text-[var(--color-primary)]">
            {{ 'nav.courses' | t }}
          </div>
          <p class="text-xs text-[var(--color-text-secondary)]">{{ 'catalog.subtitle' | t }}</p>
        </a>

        <a
          routerLink="/app/onboarding"
          class="group rounded-2xl border border-[var(--color-border)] bg-[#FFF7E6]/80 dark:bg-[var(--color-surface-card)] p-5 hover:border-[var(--color-accent-warm)] transition-colors space-y-2"
        >
          <div class="text-base font-bold text-[var(--color-text-primary)] group-hover:text-amber-800">
            {{ 'onboarding.title' | t }}
          </div>
          <p class="text-xs text-[var(--color-text-secondary)]">{{ 'landing.feature2Desc' | t }}</p>
        </a>

        <a
          routerLink="/app/profile"
          class="group rounded-2xl border border-[var(--color-border)] bg-[#DCFCE7]/50 dark:bg-[var(--color-surface-card)] p-5 hover:border-[var(--color-success)] transition-colors space-y-2"
        >
          <div class="text-base font-bold text-[var(--color-text-primary)] group-hover:text-[var(--color-success)]">
            {{ 'profile.title' | t }}
          </div>
          <p class="text-xs text-[var(--color-text-secondary)]">{{ 'landing.feature3Desc' | t }}</p>
        </a>
      </div>
    </section>
  `,
})
class StudentDashboardPage {
  private readonly session = inject(SessionStore);
  protected readonly displayName = computed(() => this.session.user()?.displayName ?? 'LangLab');
  protected readonly activeLanguage = computed(() => this.session.user()?.activeTargetLanguage ?? 'es');
}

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
