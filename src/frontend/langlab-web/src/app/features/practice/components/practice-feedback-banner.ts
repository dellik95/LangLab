import { Component, input, output } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ExerciseTypeValue, GradeResultDto } from '../../../core/practice/practice.models';
import { UiIcon } from '../../../shared/ui';

@Component({
  selector: 'll-practice-feedback-banner',
  host: { class: 'block' },
  imports: [TranslatePipe, UiIcon],
  template: `
    <div aria-live="polite">
      @if (feedback(); as fb) {
        @if (fb.gradeStatus === 'ProviderUnavailable') {
          <div class="rounded-2xl border border-[#F5A623]/50 bg-[var(--color-accent-warm-soft)] p-4 space-y-3">
            <div class="text-sm font-extrabold text-[var(--color-accent-warm-text)] flex items-center gap-2">
              <ll-icon name="alert-triangle" [size]="16" />
              <span>{{ 'practice.aiUnavailableTitle' | t }}</span>
            </div>
            @if (fb.explanation) {
              <p class="text-xs sm:text-sm text-[var(--color-text-primary)] leading-relaxed">
                {{ fb.explanation }}
              </p>
            }
            <div class="flex flex-wrap items-center gap-2 pt-1">
              <button
                type="button"
                (click)="retryRequested.emit()"
                class="inline-flex items-center gap-1.5 rounded-xl bg-[var(--color-primary)] px-3.5 py-2 text-xs font-bold text-white hover:opacity-95 cursor-pointer"
              >
                <ll-icon name="rotate-ccw" [size]="13" />
                <span>{{ 'practice.retryGradingBtn' | t }}</span>
              </button>
              <button
                type="button"
                (click)="skipRequested.emit()"
                class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2 text-xs font-bold text-[var(--color-text-primary)] hover:border-[var(--color-primary)] cursor-pointer"
              >
                {{ 'practice.skipItemBtn' | t }} →
              </button>
            </div>
          </div>
        } @else if (fb.isCorrect && !fb.accentWarning) {
          <div class="rounded-2xl border border-[var(--color-success)]/40 bg-[var(--color-success-soft)] p-4 space-y-2.5">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <div class="text-sm font-extrabold text-[var(--color-success)] flex items-center gap-2">
                <ll-icon name="check-circle" [size]="16" />
                <span>{{ 'practice.feedbackCorrect' | t }}</span>
              </div>
              <span class="rounded-lg bg-[var(--color-surface-card)]/80 px-2 py-0.5 text-xs font-extrabold text-[var(--color-success)]">
                {{ Math.round(fb.score * 100) }}%
              </span>
            </div>
            @if (fb.transcript) {
              <p class="text-xs sm:text-sm font-semibold text-[var(--color-text-primary)]">
                {{ 'practice.transcriptLabel' | t }}: <span [attr.lang]="targetLanguage()">{{ fb.transcript }}</span>
              </p>
            }
            @if (fb.explanation) {
              <p class="text-xs sm:text-sm text-[var(--color-text-primary)] leading-relaxed">
                {{ fb.explanation }}
              </p>
            }
            @if (fb.rubricFeedback && fb.rubricFeedback.length > 0) {
              <div class="grid gap-2 sm:grid-cols-2 pt-1">
                @for (crit of fb.rubricFeedback; track crit.name) {
                  <div class="rounded-xl bg-[var(--color-surface-card)]/80 px-3 py-2 text-xs space-y-1">
                    <div class="flex items-center justify-between font-bold text-[var(--color-text-primary)]">
                      <span>{{ crit.name }}</span>
                      <span>{{ Math.round(crit.score * 100) }}%</span>
                    </div>
                    <div class="h-1.5 rounded-full bg-[var(--color-surface-subtle)] overflow-hidden">
                      <div class="h-full rounded-full bg-[var(--color-success)]" [style.width.%]="crit.score * 100"></div>
                    </div>
                  </div>
                }
              </div>
            }
            @if (fb.suggestions && fb.suggestions.length > 0) {
              <ul class="list-disc pl-5 space-y-1 text-xs text-[var(--color-text-primary)]">
                @for (s of fb.suggestions; track s) {
                  <li>{{ s }}</li>
                }
              </ul>
            }
          </div>
        } @else if (fb.isCorrect && fb.accentWarning) {
          <div class="rounded-2xl border border-[#F5A623]/50 bg-[var(--color-accent-warm-soft)] p-4 space-y-1.5">
            <div class="text-sm font-extrabold text-[var(--color-accent-warm-text)] flex items-center gap-2">
              <ll-icon name="alert-triangle" [size]="16" />
              <span>{{ 'practice.feedbackAccentWarning' | t }}</span>
            </div>
            <p class="text-xs sm:text-sm font-bold text-[var(--color-text-primary)]">
              {{ 'practice.canonicalAnswerLabel' | t }}: <span [attr.lang]="targetLanguage()">{{ fb.canonicalAnswer }}</span>
            </p>
            @if (fb.explanation) {
              <p class="text-xs text-[var(--color-text-secondary)] leading-relaxed">
                {{ fb.explanation }}
              </p>
            }
          </div>
        } @else {
          <div class="rounded-2xl border border-[var(--color-danger)]/40 bg-[var(--color-danger-soft)] p-4 space-y-2.5">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <div class="text-sm font-extrabold text-[var(--color-danger)] flex items-center gap-2">
                <ll-icon name="x-circle" [size]="16" />
                <span>{{ 'practice.feedbackIncorrect' | t }}</span>
              </div>
              @if (fb.score > 0) {
                <span class="rounded-lg bg-[var(--color-surface-card)]/80 px-2 py-0.5 text-xs font-extrabold text-[var(--color-text-primary)]">
                  {{ Math.round(fb.score * 100) }}%
                </span>
              }
            </div>
            @if (fb.canonicalAnswer) {
              <p class="text-xs sm:text-sm font-bold text-[var(--color-text-primary)]">
                {{ 'practice.canonicalAnswerLabel' | t }}:
                @if (exerciseType() === 'TrueFalse') {
                  <span>{{ fb.canonicalAnswer === 'true' ? ('practice.trueOption' | t) : ('practice.falseOption' | t) }}</span>
                } @else {
                  <span [attr.lang]="targetLanguage()">{{ fb.canonicalAnswer }}</span>
                }
              </p>
            }
            @if (fb.transcript) {
              <p class="text-xs text-[var(--color-text-primary)]">
                {{ 'practice.transcriptLabel' | t }}: <span [attr.lang]="targetLanguage()">{{ fb.transcript }}</span>
              </p>
            }
            @if (fb.explanation) {
              <p class="text-xs text-[var(--color-text-secondary)] leading-relaxed">
                {{ fb.explanation }}
              </p>
            }
            @if (fb.rubricFeedback && fb.rubricFeedback.length > 0) {
              <div class="grid gap-2 sm:grid-cols-2 pt-1">
                @for (crit of fb.rubricFeedback; track crit.name) {
                  <div class="rounded-xl bg-[var(--color-surface-card)]/80 px-3 py-2 text-xs space-y-1">
                    <div class="flex items-center justify-between font-bold text-[var(--color-text-primary)]">
                      <span>{{ crit.name }}</span>
                      <span>{{ Math.round(crit.score * 100) }}%</span>
                    </div>
                    <div class="h-1.5 rounded-full bg-[var(--color-surface-subtle)] overflow-hidden">
                      <div class="h-full rounded-full bg-[var(--color-primary)]" [style.width.%]="crit.score * 100"></div>
                    </div>
                  </div>
                }
              </div>
            }
            @if (fb.suggestions && fb.suggestions.length > 0) {
              <ul class="list-disc pl-5 space-y-1 text-xs text-[var(--color-text-primary)]">
                @for (s of fb.suggestions; track s) {
                  <li>{{ s }}</li>
                }
              </ul>
            }
          </div>
        }
      }
    </div>
  `,
})
export class PracticeFeedbackBanner {
  protected readonly Math = Math;
  readonly feedback = input<GradeResultDto | null>(null);
  readonly exerciseType = input.required<ExerciseTypeValue>();
  readonly targetLanguage = input<string>('es');
  readonly retryRequested = output<void>();
  readonly skipRequested = output<void>();
}
