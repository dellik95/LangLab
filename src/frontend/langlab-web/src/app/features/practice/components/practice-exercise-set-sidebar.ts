import { Component, inject, input, output } from '@angular/core';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ExerciseSessionItemDto } from '../../../core/practice/practice.models';
import { UiCard, UiIcon } from '../../../shared/ui';

@Component({
  selector: 'll-practice-exercise-set-sidebar',
  host: { class: 'block' },
  imports: [TranslatePipe, UiCard, UiIcon],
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
                [title]="stepLabel(step)"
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
                    <ll-icon name="check" [size]="12" />
                  } @else if (step.isAnswered && !step.isCorrect) {
                    <ll-icon name="x" [size]="12" />
                  } @else {
                    {{ idx + 1 }}
                  }
                </span>
                <span class="line-clamp-2 leading-snug">
                  {{ stepLabel(step) }}
                </span>
              </button>
            </li>
          }
        </ol>

        <p class="flex items-center gap-1.5 text-[11px] text-[var(--color-text-secondary)] pt-2 border-t border-[var(--color-border)]">
          <ll-icon name="info" [size]="13" class="shrink-0" />
          <span>{{ 'practice.keyboardHint' | t }}</span>
        </p>
      </div>
    </ll-card>
  `,
})
export class PracticeExerciseSetSidebar {
  private readonly i18n = inject(I18nStore);

  readonly items = input.required<readonly ExerciseSessionItemDto[]>();
  readonly currentIndex = input.required<number>();
  readonly selectIndex = output<number>();

  protected stepLabel(step: ExerciseSessionItemDto): string {
    const modeLabel = this.i18n.translate(`practice.mode_${step.prompt.type.toLowerCase()}`);
    const topic = step.prompt.topic?.trim();
    if (!topic || topic.toLowerCase() === modeLabel.toLowerCase()) {
      return modeLabel;
    }
    return `${modeLabel} · ${topic}`;
  }
}
