import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../../core/ai/ai-api.service';
import {
  PlacementAnswerSubmission,
  PlacementEvaluationResultDto,
  PlacementTestDto,
} from '../../core/ai/ai.models';
import { isApiError } from '../../core/api/api-error.model';
import { DEFAULT_LOCALES } from '../../core/constants/app.constants';
import { I18nStore, UiLocale } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import {
  PlacementAttemptDto,
  Wave5LearningApiService,
} from '../../core/learning/wave5-learning-api.service';
import {
  OnboardingStepValue,
  ProfileApiService,
  UserProfileDto,
} from '../../core/profile/profile-api.service';
import { SessionStore } from '../../core/session/session.store';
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
  private readonly profileApi = inject(ProfileApiService);
  private readonly aiApi = inject(AiApiService);
  private readonly learningApi = inject(Wave5LearningApiService);
  private readonly sessionStore = inject(SessionStore);
  private readonly i18n = inject(I18nStore);
  private readonly router = inject(Router);

  protected readonly stepNumbers = [1, 2, 3, 4] as const;
  protected readonly cefrLevels = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'] as const;
  protected readonly allowedDailyMinutes = [5, 10, 15, 20, 30] as const;

  protected readonly goalOptions = [
    { id: 'travel', labelKey: 'onboarding.goalTravel' },
    { id: 'work', labelKey: 'onboarding.goalWork' },
    { id: 'study', labelKey: 'onboarding.goalStudy' },
    { id: 'relocation', labelKey: 'onboarding.goalRelocation' },
    { id: 'culture', labelKey: 'onboarding.goalCulture' },
  ] as const;

  protected readonly interestOptions = [
    { id: 'food', labelKey: 'onboarding.interestFood' },
    { id: 'cinema', labelKey: 'onboarding.interestCinema' },
    { id: 'tech', labelKey: 'onboarding.interestTech' },
    { id: 'travel', labelKey: 'onboarding.interestTravel' },
    { id: 'daily-life', labelKey: 'onboarding.interestDailyLife' },
    { id: 'business', labelKey: 'onboarding.interestBusiness' },
  ] as const;

  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);

  protected readonly profileVersion = signal(1);
  protected readonly step = signal(1);
  protected readonly activeTargetLanguage = signal<string>(DEFAULT_LOCALES.defaultTarget);
  protected readonly selectedGoals = signal<readonly string[]>([]);
  protected readonly selectedLevel = signal<string>('A1');
  protected readonly selectedInterests = signal<readonly string[]>([]);
  protected readonly dailyMinutes = signal<number>(15);
  protected readonly uiLocale = signal<UiLocale>(DEFAULT_LOCALES.defaultUi);
  protected readonly timezone = signal<string>('UTC');

  // --- Persistent Adaptive Placement Test state (Step 2, #37) ---
  protected readonly placementOpen = signal(false);
  protected readonly placementLoading = signal(false);
  protected readonly placementEvaluating = signal(false);
  protected readonly adaptiveAttempt = signal<PlacementAttemptDto | null>(null);
  protected readonly selectedAdaptiveOption = signal<number | null>(null);
  protected readonly placementTest = signal<PlacementTestDto | null>(null);
  protected readonly placementIndex = signal(0);
  protected readonly placementAnswers = signal<Readonly<Record<string, number>>>({});
  protected readonly placementSelfNote = signal('');
  protected readonly placementResult = signal<PlacementEvaluationResultDto | null>(null);

  protected readonly currentPlacementQuestion = computed(() => {
    const adaptive = this.adaptiveAttempt();
    if (adaptive) {
      return adaptive.nextQuestion;
    }
    const test = this.placementTest();
    if (!test || test.questions.length === 0) {
      return null;
    }
    return test.questions[this.placementIndex()] ?? null;
  });

  protected readonly placementTotal = computed(
    () => this.adaptiveAttempt()?.totalPlannedQuestions ?? this.placementTest()?.questions.length ?? 0,
  );

  protected readonly placementAnsweredCount = computed(
    () => this.adaptiveAttempt()?.answeredCount ?? Object.keys(this.placementAnswers()).length,
  );

  protected readonly placementProgressPercent = computed(() => {
    const total = this.placementTotal();
    if (total === 0) return 0;
    const answered = this.placementAnsweredCount();
    return Math.min(100, Math.round((Math.min(answered + 1, total) / total) * 100));
  });

  protected readonly isLastPlacementQuestion = computed(() => {
    const adaptive = this.adaptiveAttempt();
    if (adaptive) {
      return adaptive.readyToFinish;
    }
    const total = this.placementTotal();
    return total > 0 && this.placementIndex() >= total - 1;
  });

  async ngOnInit(): Promise<void> {
    try {
      const profile = await firstValueFrom(this.profileApi.getProfile());
      this.hydrateFromProfile(profile);
      try {
        const latest = await firstValueFrom(
          this.learningApi.getLatestPlacement(this.activeTargetLanguage()),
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
    this.i18n.setLocale(next);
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
    this.placementAnswers.set({});
    this.selectedAdaptiveOption.set(null);
    this.placementSelfNote.set('');
    this.placementIndex.set(0);
    this.placementOpen.set(true);
    this.placementLoading.set(true);

    try {
      const attempt = await firstValueFrom(
        this.learningApi.startOrResumePlacement({
          targetLanguage: this.activeTargetLanguage(),
          instructionLocale: this.i18n.locale(),
          forceRestart,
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

  protected selectPlacementOption(questionId: string, optionIndex: number): void {
    if (this.adaptiveAttempt()) {
      this.selectedAdaptiveOption.set(optionIndex);
      return;
    }
    this.placementAnswers.update((current) => ({
      ...current,
      [questionId]: optionIndex,
    }));
  }

  protected isPlacementOptionSelected(questionId: string, optionIndex: number): boolean {
    if (this.adaptiveAttempt()) {
      return this.selectedAdaptiveOption() === optionIndex;
    }
    return this.placementAnswers()[questionId] === optionIndex;
  }

  protected prevPlacementQuestion(): void {
    this.placementIndex.update((i) => Math.max(0, i - 1));
  }

  protected async nextPlacementQuestion(): Promise<void> {
    const adaptive = this.adaptiveAttempt();
    const currentQ = adaptive?.nextQuestion;
    const selectedOpt = this.selectedAdaptiveOption();
    if (adaptive && currentQ && selectedOpt !== null && !this.placementEvaluating()) {
      this.placementEvaluating.set(true);
      this.errorMessage.set(null);
      try {
        const updated = await firstValueFrom(
          this.learningApi.submitPlacementAnswer(adaptive.attemptId, currentQ.id, selectedOpt),
        );
        this.adaptiveAttempt.set(updated);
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

    const maxIndex = Math.max(0, this.placementTotal() - 1);
    this.placementIndex.update((i) => Math.min(maxIndex, i + 1));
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
          this.learningApi.finishPlacement(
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

    const answerEntries = Object.entries(this.placementAnswers());
    if (answerEntries.length === 0) {
      return;
    }

    this.placementEvaluating.set(true);
    this.errorMessage.set(null);
    this.traceId.set(null);

    const answers: PlacementAnswerSubmission[] = answerEntries.map(
      ([questionId, selectedOptionIndex]) => ({ questionId, selectedOptionIndex }),
    );

    try {
      const result = await firstValueFrom(
        this.aiApi.evaluatePlacementTest({
          targetLanguage: this.activeTargetLanguage(),
          instructionLocale: this.i18n.locale(),
          answers,
          selfNote: this.placementSelfNote().trim() || undefined,
        }),
      );
      this.placementResult.set(result);
      this.selectedLevel.set(result.recommendedLevel);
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
  }

  private applyCompletedAdaptiveResult(finished: PlacementAttemptDto): void {
    const level = finished.recommendedLevel ?? 'A1';
    this.placementResult.set({
      recommendedLevel: level,
      scorePercent: finished.scorePercent,
      correctCount: finished.correctCount,
      totalQuestions: finished.answeredCount || finished.totalPlannedQuestions,
      summary: finished.summary ?? '',
      strengths: finished.strengths,
      focusAreas: finished.focusAreas,
      breakdown: finished.breakdown,
      model: 'adaptive-cefr',
      traceId: finished.attemptId,
      usedAiEvaluation: false,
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
      const updated = await firstValueFrom(
        this.profileApi.patchProfile({
          expectedVersion: this.profileVersion(),
          activeTargetLanguage: this.activeTargetLanguage(),
          goals: currentStep === 1 ? this.selectedGoals() : undefined,
          levelCode: currentStep === 2 ? this.selectedLevel() : undefined,
          interests: currentStep === 3 ? this.selectedInterests() : undefined,
          dailyMinutes: isFinal ? this.dailyMinutes() : undefined,
          uiLocale: isFinal ? this.uiLocale() : undefined,
          timezone: isFinal ? this.timezone() : undefined,
          onboardingStep: this.stepEnumFor(currentStep),
          completeOnboarding: isFinal,
        }),
      );

      this.profileVersion.set(updated.version);

      if (isFinal) {
        const currentUser = this.sessionStore.user();
        if (currentUser) {
          this.sessionStore.updateUser({
            ...currentUser,
            uiLocale: updated.uiLocale,
            activeTargetLanguage: updated.activeTargetLanguage,
            onboardingCompleted: true,
          });
        }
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
