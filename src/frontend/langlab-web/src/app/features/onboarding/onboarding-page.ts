import { LanguageRegistryStore } from '../../core/languages/language-registry.store';
import { NgOptimizedImage } from '@angular/common';
import { linkedSignal, Component, computed, inject, OnInit, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { PlacementEvaluationResultDto } from '../../core/ai/ai.models';
import { isApiError } from '../../core/api/api-error.model';
import { DEFAULT_LOCALES } from '../../core/constants/app.constants';
import { I18nStore, UiLocale } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { PlacementApiService, PlacementAttemptDto } from '../../core/learning/placement-api.service';
import {
  OnboardingStepValue,
  UserProfileDto,
} from '../../core/profile/profile-api.service';
import { SessionProfile } from '../../core/session/session-profile';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import {
  TargetLanguageSelector,
  UiAlert,
  UiBadge,
  UiButton,
  UiField,
  UiSelectionCard,
  UiStateBox,
} from '../../shared/ui';

const STEP_MAP: Readonly<Record<OnboardingStepValue, number>> = {
  NotStarted: 1,
  Goals: 2,
  Level: 3,
  Interests: 4,
  Plan: 4,
  Completed: 4,
};

@Component({
  selector: 'll-onboarding-page',
  imports: [
    NgOptimizedImage,
    ThemeImagePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiField,
    UiSelectionCard,
    UiStateBox,
    TargetLanguageSelector,
  ],
  templateUrl: './onboarding-page.html',
})
export class OnboardingPage implements OnInit {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly profile = inject(SessionProfile);
  private readonly placementApi = inject(PlacementApiService);
  private readonly i18n = inject(I18nStore);
  private readonly router = inject(Router);

  protected readonly stepNumbers = [1, 2, 3, 4] as const;
  protected readonly cefrLevels = this.languageStore.levels;
  protected readonly allowedDailyMinutes = this.languageStore.dailyMinutes;

  protected readonly goalOptions = computed(() =>
    this.suggestions('goal', this.languageStore.goals(), { travel: '✈️', work: '💼', study: '🎓', relocation: '🏡', culture: '🎭' }));
  protected readonly interestOptions = computed(() =>
    this.suggestions('interest', this.languageStore.interests(), {
      food: '🥘', cinema: '🎬', tech: '💻', travel: '🗺️', 'daily-life': '☕', business: '📊',
    }));

  protected readonly levelDescription = this.i18n.levelDescription;

  private suggestions(kind: 'interest' | 'goal', codes: readonly string[], icons: Record<string, string>) {
    return codes.map(id => {
      const suffix = id.split('-').map(part => part.charAt(0).toUpperCase() + part.slice(1)).join('');
      const key = 'onboarding.' + kind + suffix;
      const label = this.i18n.translate(key);
      return { id, label: label === key ? id : label, icon: icons[id] ?? '✨' };
    });
  }

  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);

  protected readonly profileVersion = signal(1);
  protected readonly step = signal(1);
  protected readonly activeTargetLanguage = signal<string>(DEFAULT_LOCALES.defaultTarget);
  protected readonly selectedGoals = signal<readonly string[]>([]);
  protected readonly selectedLevel = linkedSignal<readonly string[], string>({
    source: this.cefrLevels,
    computation: (levels, previous) => previous?.value && levels.includes(previous.value) ? previous.value : levels[0] ?? '',
  });
  protected readonly selectedInterests = signal<readonly string[]>([]);
  protected readonly dailyMinutes = this.languageStore.dailyMinutesSelection();
  protected readonly uiLocale = signal<UiLocale>(DEFAULT_LOCALES.defaultUi);
  protected readonly timezone = signal<string>('UTC');

  // --- Persistent Adaptive Placement Test state (Step 2, #37) ---
  protected readonly placementOpen = signal(false);
  protected readonly placementLoading = signal(false);
  protected readonly placementEvaluating = signal(false);
  protected readonly adaptiveAttempt = signal<PlacementAttemptDto | null>(null);
  protected readonly selectedAdaptiveOption = signal<number | null>(null);
  protected readonly responseText = signal('');
  protected readonly placementSelfNote = signal('');
  protected readonly placementResult = signal<PlacementEvaluationResultDto | null>(null);

  protected readonly currentPlacementQuestion = computed(() => this.adaptiveAttempt()?.nextQuestion);
  protected readonly placementTotal = computed(() => this.adaptiveAttempt()?.totalPlannedQuestions ?? 0);
  protected readonly placementAnsweredCount = computed(() => this.adaptiveAttempt()?.answeredCount ?? 0);
  protected readonly canSubmitAnswer = computed(() => this.currentPlacementQuestion()?.options.length
    ? this.selectedAdaptiveOption() !== null : !!this.responseText().trim());

  protected readonly placementProgressPercent = computed(() => {
    const total = this.placementTotal();
    if (total === 0) return 0;
    const answered = this.placementAnsweredCount();
    return Math.min(100, Math.round((Math.min(answered + 1, total) / total) * 100));
  });

  async ngOnInit(): Promise<void> {
    try {
      const profile = await this.profile.read();
      if (!profile) return;
      this.hydrateFromProfile(profile);
      try {
        const latest = await firstValueFrom(
          this.placementApi.getLatestPlacement(this.activeTargetLanguage()),
        );
        if (latest && latest.status === 'Completed' && latest.recommendedLevel) {
          this.applyCompletedAdaptiveResult(latest);
        }
      } catch {
        // Optional latest placement restore
      }
    } catch {
      this.timezone.set(Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC');
    } finally {
      this.loading.set(false);
    }
  }

  protected toggleGoal(goalId: string): void {
    this.selectedGoals.update((list) =>
      list.includes(goalId) ? list.filter((g) => g !== goalId) : [...list, goalId],
    );
  }

  protected toggleInterest(interestId: string): void {
    this.selectedInterests.update((list) =>
      list.includes(interestId) ? list.filter((i) => i !== interestId) : [...list, interestId],
    );
  }

  protected onLocaleSelect(event: Event): void {
    const next = (event.target as HTMLSelectElement).value === 'en' ? 'en' : 'uk';
    this.uiLocale.set(next);
  }

  protected onTimezoneInput(event: Event): void {
    this.timezone.set((event.target as HTMLInputElement).value);
  }

  protected async startPlacementTest(forceRestart = false): Promise<void> {
    if (this.placementLoading()) {
      return;
    }

    this.errorMessage.set(null);
    this.traceId.set(null);
    this.placementResult.set(null);
    this.responseText.set('');
    this.selectedAdaptiveOption.set(null);
    this.placementSelfNote.set('');
    this.adaptiveAttempt.set(null);
    this.placementOpen.set(true);
    this.placementLoading.set(true);

    try {
      const attempt = await firstValueFrom(
        this.placementApi.startOrResumePlacement({
          targetLanguage: this.activeTargetLanguage(),
          instructionLocale: this.i18n.locale(),
          forceRestart,
          goals: this.selectedGoals(),
        }),
      );
      this.adaptiveAttempt.set(attempt);
    } catch (error: unknown) {
      this.placementOpen.set(false);
      if (isApiError(error)) {
        this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.placementLoading.set(false);
    }
  }

  protected closePlacementTest(): void {
    this.placementOpen.set(false);
  }

  protected async nextPlacementQuestion(skipped = false): Promise<void> {
    const adaptive = this.adaptiveAttempt();
    const currentQ = adaptive?.nextQuestion;
    const selectedOpt = this.selectedAdaptiveOption();
    if (adaptive && currentQ && (skipped || this.canSubmitAnswer()) && !this.placementEvaluating()) {
      this.placementEvaluating.set(true);
      this.errorMessage.set(null);
      try {
        const updated = await firstValueFrom(
          this.placementApi.submitPlacementAnswer(adaptive.attemptId, currentQ.id, skipped ? null : selectedOpt,
            skipped || currentQ.options.length ? undefined : this.responseText().trim(), skipped),
        );
        this.adaptiveAttempt.set(updated);
        this.responseText.set('');
        this.selectedAdaptiveOption.set(null);
      } catch (error: unknown) {
        if (isApiError(error)) {
          this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
          this.traceId.set(error.traceId);
        } else {
          this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
        }
      } finally {
        this.placementEvaluating.set(false);
      }
      return;
    }

  }

  protected onPlacementSelfNoteInput(event: Event): void {
    this.placementSelfNote.set((event.target as HTMLTextAreaElement).value);
  }

  protected async submitPlacementTest(): Promise<void> {
    if (this.placementEvaluating()) {
      return;
    }

    const adaptive = this.adaptiveAttempt();
    if (adaptive) {
      this.placementEvaluating.set(true);
      this.errorMessage.set(null);
      this.traceId.set(null);
      try {
        const finished = await firstValueFrom(
          this.placementApi.finishPlacement(
            adaptive.attemptId,
            this.placementSelfNote().trim() || undefined,
          ),
        );
        this.adaptiveAttempt.set(finished);
        this.applyCompletedAdaptiveResult(finished);
        this.placementOpen.set(false);
      } catch (error: unknown) {
        if (isApiError(error)) {
          this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
          this.traceId.set(error.traceId);
        } else {
          this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
        }
      } finally {
        this.placementEvaluating.set(false);
      }
      return;
    }

  }

  private applyCompletedAdaptiveResult(finished: PlacementAttemptDto): void {
    const level = finished.recommendedLevel ?? this.cefrLevels()[0] ?? '';
    this.placementResult.set({
      recommendedLevel: level,
      scorePercent: finished.scorePercent,
      correctCount: finished.correctCount,
      totalQuestions: finished.breakdown.reduce((sum, band) => sum + band.total, 0),
      summary: finished.summary ?? '',
      strengths: finished.strengths,
      focusAreas: finished.focusAreas,
      breakdown: finished.breakdown,
      model: 'adaptive-cefr',
      traceId: finished.attemptId,
      usedAiEvaluation: !!finished.usedAiEvaluation,
    });
    this.selectedLevel.set(level);
  }

  protected goBack(): void {
    this.placementOpen.set(false);
    this.step.update((s) => Math.max(1, s - 1));
  }

  protected async skipOnboarding(): Promise<void> {
    await this.router.navigateByUrl('/app');
  }

  protected async saveAndContinue(): Promise<void> {
    if (this.saving()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    this.traceId.set(null);

    const currentStep = this.step();
    const isFinal = currentStep === 4;

    try {
      const updated = await this.profile.save({
        expectedVersion: this.profileVersion(),
        activeTargetLanguage: this.activeTargetLanguage(),
        goals: currentStep === 1 ? this.selectedGoals() : undefined,
        levelCode: currentStep === 2 ? this.selectedLevel() || undefined : undefined,
        interests: currentStep === 3 ? this.selectedInterests() : undefined,
        dailyMinutes: isFinal ? this.dailyMinutes() || undefined : undefined,
        uiLocale: isFinal ? this.uiLocale() : undefined,
        timezone: isFinal ? this.timezone() : undefined,
        onboardingStep: this.stepEnumFor(currentStep),
        completeOnboarding: isFinal,
      });
      if (!updated) return;
      this.profileVersion.set(updated.version);

      if (isFinal) {
        await this.router.navigateByUrl('/app');
      } else {
        this.placementOpen.set(false);
        this.step.set(currentStep + 1);
      }
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.saving.set(false);
    }
  }

  private hydrateFromProfile(profile: UserProfileDto): void {
    this.profileVersion.set(profile.version);
    this.activeTargetLanguage.set(profile.activeTargetLanguage);
    this.uiLocale.set(profile.uiLocale === 'en' ? 'en' : 'uk');
    this.timezone.set(profile.timezone || 'UTC');

    const lp = profile.activeLanguageProfile;
    this.selectedGoals.set(lp.goals);
    if (lp.levelCode) {
      this.selectedLevel.set(lp.levelCode);
    }
    this.selectedInterests.set(lp.interests);
    this.dailyMinutes.set(lp.dailyMinutes);
    this.step.set(STEP_MAP[lp.onboardingStep] ?? 1);
  }

  private stepEnumFor(stepNumber: number): OnboardingStepValue {
    switch (stepNumber) {
      case 1:
        return 'Goals';
      case 2:
        return 'Level';
      case 3:
        return 'Interests';
      default:
        return 'Completed';
    }
  }
}
