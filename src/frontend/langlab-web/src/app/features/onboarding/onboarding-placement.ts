import { computed, inject, Signal, signal, WritableSignal } from '@angular/core';
import { isApiError } from '../../core/api/api-error.model';
import { I18nStore } from '../../core/i18n/i18n.store';
import { firstValueFrom } from 'rxjs';
import { PlacementEvaluationResultDto } from '../../core/ai/ai.models';
import { PlacementApiService, PlacementAttemptDto } from '../../core/learning/placement-api.service';

export class OnboardingPlacement {
  private readonly placementApi = inject(PlacementApiService);
  private readonly i18n = inject(I18nStore);

  constructor(
    private readonly activeTargetLanguage: Signal<string>,
    private readonly selectedGoals: Signal<readonly string[]>,
    private readonly cefrLevels: Signal<readonly string[]>,
    private readonly selectedLevel: WritableSignal<string>,
    private readonly errorMessage: WritableSignal<string | null>,
    private readonly traceId: WritableSignal<string | null>,
  ) {}

  async restore(): Promise<void> {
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
  }

  // --- Persistent Adaptive Placement Test state (Step 2, #37) ---
  readonly placementOpen = signal(false);
  readonly placementLoading = signal(false);
  readonly placementEvaluating = signal(false);
  readonly adaptiveAttempt = signal<PlacementAttemptDto | null>(null);
  readonly selectedAdaptiveOption = signal<number | null>(null);
  readonly responseText = signal('');
  readonly placementSelfNote = signal('');
  readonly placementResult = signal<PlacementEvaluationResultDto | null>(null);

  readonly currentPlacementQuestion = computed(() => this.adaptiveAttempt()?.nextQuestion);
  readonly placementTotal = computed(() => this.adaptiveAttempt()?.totalPlannedQuestions ?? 0);
  readonly placementAnsweredCount = computed(() => this.adaptiveAttempt()?.answeredCount ?? 0);
  readonly canSubmitAnswer = computed(() => this.currentPlacementQuestion()?.options.length
    ? this.selectedAdaptiveOption() !== null : !!this.responseText().trim());

  readonly placementProgressPercent = computed(() => {
    const total = this.placementTotal();
    if (total === 0) return 0;
    const answered = this.placementAnsweredCount();
    return Math.min(100, Math.round((Math.min(answered + 1, total) / total) * 100));
  });

  reset(): void {
    this.placementOpen.set(false);
    this.placementResult.set(null);
    this.responseText.set('');
    this.selectedAdaptiveOption.set(null);
    this.placementSelfNote.set('');
    this.adaptiveAttempt.set(null);
  }

  async startPlacementTest(forceRestart = false): Promise<void> {
    if (this.placementLoading() || this.placementEvaluating()) {
      return;
    }

    this.errorMessage.set(null);
    this.traceId.set(null);
    this.reset();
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
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.placementLoading.set(false);
    }
  }

  closePlacementTest(): void {
    this.placementOpen.set(false);
  }

  async nextPlacementQuestion(skipped = false): Promise<void> {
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
          this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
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

  onPlacementSelfNoteInput(event: Event): void {
    this.placementSelfNote.set((event.target as HTMLTextAreaElement).value);
  }

  async submitPlacementTest(): Promise<void> {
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
          this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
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
}
