import { Component, input, output } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ExerciseSessionItemDto } from '../../../core/practice/practice.models';
import { UiCard } from '../../../shared/ui';

@Component({
  selector: 'll-practice-exercise-set-sidebar',
  host: { class: 'block' },
  imports: [TranslatePipe, UiCard],
  template: `
    <ll-card padding="lg">
      <div class="space-y-4">
        <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
          {{ 'practice.exerciseSetTitle' | t }}
        </h2>

        <ol class="space-y-1.5">
          @for (step of items(); track step.sessionItemId; let idx = $index) {
            <li>
              <button
                type="button"
                (click)="selectIndex.emit(idx)"
                class="w-full text-left rounded-xl px-3 py-2.5 text-xs font-semibold transition-colors flex items-center gap-3 cursor-pointer"
                [class.bg-[var(--color-primary-soft)]]="idx === currentIndex()"
                [class.text-[var(--color-primary-on-soft)]]="idx === currentIndex()"
                [class.text-[var(--color-text-primary)]]="idx !== currentIndex()"
              >
                <span
                  class="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-full text-[11px] font-extrabold"
                  [class.bg-[var(--color-success)]]="step.isAnswered && step.isCorrect"
                  [class.text-white]="step.isAnswered || idx === currentIndex()"
                  [class.bg-[var(--color-danger-solid)]]="step.isAnswered && !step.isCorrect"
                  [class.bg-[var(--color-primary)]]="!step.isAnswered && idx === currentIndex()"
                  [class.bg-[var(--color-surface-subtle)]]="!step.isAnswered && idx !== currentIndex()"
                >
                  @if (step.isAnswered && step.isCorrect) {
                    ✓
                  } @else if (step.isAnswered && !step.isCorrect) {
                    ✕
                  } @else {
                    {{ idx + 1 }}
                  }
                </span>
                <span class="truncate">
                  {{ ('practice.mode_' + step.prompt.type.toLowerCase()) | t }}
                  @if (step.prompt.topic) {
                    · {{ step.prompt.topic }}
                  }
                </span>
              </button>
            </li>
          }
        </ol>

        <p class="text-[11px] text-[var(--color-text-secondary)] pt-2 border-t border-[var(--color-border)]">
          ⌨️ {{ 'practice.keyboardHint' | t }}
        </p>
      </div>
    </ll-card>
  `,
})
export class PracticeExerciseSetSidebar {
  readonly items = input.required<readonly ExerciseSessionItemDto[]>();
  readonly currentIndex = input.required<number>();
  readonly selectIndex = output<number>();
}
