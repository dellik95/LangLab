import { Component, computed, input, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiIcon, type UiIconName } from '../icon/ui-icon';
import { UiRichText } from '../rich-text/ui-rich-text';
import type { HandbookTrueFalseItem } from './handbook.models';

@Component({
  selector: 'll-handbook-true-false-block',
  imports: [TranslatePipe, UiBadge, UiButton, UiIcon, UiRichText],
  host: { class: 'block min-w-0' },
  template: `
    <div id="handbook-true-false" class="scroll-mt-24 rounded-3xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 sm:p-6 shadow-2xs space-y-4">
      <div class="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--color-border)] pb-3">
        <div class="flex items-center gap-3">
          <span class="inline-flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]">
            <ll-icon [name]="customIcon() ?? 'bolt'" [size]="18" />
          </span>
          <div>
            <h3 class="text-lg sm:text-xl font-extrabold text-[var(--color-text-primary)]">
              {{ heading() || ('builder.blockTrueFalse' | t) }}
            </h3>
            <p class="text-xs text-[var(--color-text-secondary)]">
              {{ 'builder.blockTrueFalseDesc' | t }}
            </p>
          </div>
        </div>

        <div class="flex items-center gap-2">
          <ll-badge [tone]="score().correct === items().length && items().length > 0 ? 'success' : 'primary'">
            {{ score().correct }} / {{ items().length }}
          </ll-badge>
          @if (score().answered > 0) {
            <ll-button size="sm" variant="secondary" (clicked)="reset()">
              {{ 'lesson.retryQuiz' | t }}
            </ll-button>
          }
        </div>
      </div>

      <div [class]="variant() === 'grid-2' ? 'grid gap-3 md:grid-cols-2' : 'space-y-3'">
        @for (item of items(); track $index; let idx = $index) {
          @let choice = answers()[idx];
          @let answered = choice !== undefined;
          @let correct = answered && choice === item.isTrue;
          <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3.5 sm:p-4 space-y-3 text-left">
            <p class="text-sm font-bold text-[var(--color-text-primary)] leading-snug">
              {{ idx + 1 }}. {{ item.statement }}
            </p>

            <div class="grid grid-cols-2 gap-2">
              <button
                type="button"
                (click)="pick(idx, true)"
                [attr.aria-pressed]="choice === true"
                class="rounded-xl border px-3 py-2 text-xs sm:text-sm font-bold transition-all cursor-pointer flex items-center justify-center gap-1.5"
                [class.border-[var(--color-success)]]="answered && item.isTrue"
                [class.bg-[var(--color-success-soft)]]="answered && item.isTrue"
                [class.text-[var(--color-success)]]="answered && item.isTrue"
                [class.border-[var(--color-danger)]]="choice === true && !item.isTrue"
                [class.bg-[var(--color-danger-soft)]]="choice === true && !item.isTrue"
                [class.text-[var(--color-danger)]]="choice === true && !item.isTrue"
                [class.border-[var(--color-border)]]="!answered || (!item.isTrue && choice !== true)"
                [class.bg-[var(--color-surface-card)]]="!answered || (!item.isTrue && choice !== true)"
                [class.text-[var(--color-text-primary)]]="!answered || (!item.isTrue && choice !== true)"
              >
                <ll-icon name="check" [size]="14" />
                <span>{{ 'builder.tfTrue' | t }}</span>
              </button>

              <button
                type="button"
                (click)="pick(idx, false)"
                [attr.aria-pressed]="choice === false"
                class="rounded-xl border px-3 py-2 text-xs sm:text-sm font-bold transition-all cursor-pointer flex items-center justify-center gap-1.5"
                [class.border-[var(--color-success)]]="answered && !item.isTrue"
                [class.bg-[var(--color-success-soft)]]="answered && !item.isTrue"
                [class.text-[var(--color-success)]]="answered && !item.isTrue"
                [class.border-[var(--color-danger)]]="choice === false && item.isTrue"
                [class.bg-[var(--color-danger-soft)]]="choice === false && item.isTrue"
                [class.text-[var(--color-danger)]]="choice === false && item.isTrue"
                [class.border-[var(--color-border)]]="!answered || (item.isTrue && choice !== false)"
                [class.bg-[var(--color-surface-card)]]="!answered || (item.isTrue && choice !== false)"
                [class.text-[var(--color-text-primary)]]="!answered || (item.isTrue && choice !== false)"
              >
                <ll-icon name="x" [size]="14" />
                <span>{{ 'builder.tfFalse' | t }}</span>
              </button>
            </div>

            @if (answered && item.explanation) {
              <div
                class="rounded-xl px-3 py-2 text-xs font-medium"
                [class.bg-[var(--color-success-soft)]]="correct"
                [class.text-[var(--color-success)]]="correct"
                [class.bg-[var(--color-accent-warm-soft)]]="!correct"
                [class.text-[var(--color-accent-warm-text)]]="!correct"
              >
                <ll-rich-text [content]="item.explanation" [inline]="true" />
              </div>
            }
          </div>
        }
      </div>
    </div>
  `,
})
export class HandbookTrueFalseBlock {
  readonly items = input.required<readonly HandbookTrueFalseItem[]>();
  readonly heading = input<string>('');
  readonly variant = input<'cards' | 'grid-2'>('cards');
  readonly customIcon = input<UiIconName | null>(null);

  protected readonly answers = signal<Readonly<Record<number, boolean>>>({});

  protected readonly score = computed(() => {
    const map = this.answers();
    const list = this.items();
    let answered = 0;
    let correct = 0;
    list.forEach((item, idx) => {
      if (map[idx] !== undefined) {
        answered++;
        if (map[idx] === item.isTrue) correct++;
      }
    });
    return { answered, correct };
  });

  protected pick(idx: number, val: boolean): void {
    this.answers.update((prev) => ({ ...prev, [idx]: val }));
  }

  protected reset(): void {
    this.answers.set({});
  }
}
