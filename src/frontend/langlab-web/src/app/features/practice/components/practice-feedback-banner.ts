import { Component, input } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ExerciseTypeValue, GradeResultDto } from '../../../core/practice/practice.models';

@Component({
  selector: 'll-practice-feedback-banner',
  host: { class: 'block' },
  imports: [TranslatePipe],
  template: `
    <div aria-live="polite">
      @if (feedback(); as fb) {
        @if (fb.isCorrect && !fb.accentWarning) {
          <div class="rounded-2xl border border-[var(--color-success)]/40 bg-[var(--color-success-soft)] p-4 space-y-1.5">
            <div class="text-sm font-extrabold text-[var(--color-success)] flex items-center gap-2">
              <span aria-hidden="true">✓</span>
              <span>{{ 'practice.feedbackCorrect' | t }}</span>
            </div>
            @if (fb.explanation) {
              <p class="text-xs sm:text-sm text-[var(--color-text-primary)] leading-relaxed">
                {{ fb.explanation }}
              </p>
            }
          </div>
        } @else if (fb.isCorrect && fb.accentWarning) {
          <div class="rounded-2xl border border-[#F5A623]/50 bg-[var(--color-accent-warm-soft)] p-4 space-y-1.5">
            <div class="text-sm font-extrabold text-[var(--color-accent-warm-text)] flex items-center gap-2">
              <span aria-hidden="true">⚠️</span>
              <span>{{ 'practice.feedbackAccentWarning' | t }}</span>
            </div>
            <p class="text-xs sm:text-sm font-bold text-[var(--color-text-primary)]">
              {{ 'practice.canonicalAnswerLabel' | t }}: <span lang="es">{{ fb.canonicalAnswer }}</span>
            </p>
            @if (fb.explanation) {
              <p class="text-xs text-[var(--color-text-secondary)] leading-relaxed">
                {{ fb.explanation }}
              </p>
            }
          </div>
        } @else {
          <div class="rounded-2xl border border-[var(--color-danger)]/40 bg-[var(--color-danger-soft)] p-4 space-y-1.5">
            <div class="text-sm font-extrabold text-[var(--color-danger)] flex items-center gap-2">
              <span aria-hidden="true">✕</span>
              <span>{{ 'practice.feedbackIncorrect' | t }}</span>
            </div>
            <p class="text-xs sm:text-sm font-bold text-[var(--color-text-primary)]">
              {{ 'practice.canonicalAnswerLabel' | t }}:
              @if (exerciseType() === 'TrueFalse') {
                <span>{{ fb.canonicalAnswer === 'true' ? ('practice.trueOption' | t) : ('practice.falseOption' | t) }}</span>
              } @else {
                <span lang="es">{{ fb.canonicalAnswer }}</span>
              }
            </p>
            @if (fb.explanation) {
              <p class="text-xs text-[var(--color-text-secondary)] leading-relaxed">
                {{ fb.explanation }}
              </p>
            }
          </div>
        }
      }
    </div>
  `,
})
export class PracticeFeedbackBanner {
  readonly feedback = input<GradeResultDto | null>(null);
  readonly exerciseType = input.required<ExerciseTypeValue>();
}
