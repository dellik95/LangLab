import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LearningPathModuleDto } from '../../../core/vocabulary/vocabulary.models';
import { UiBadge, UiIcon, UiLink } from '../../../shared/ui';

@Component({
  selector: 'll-learning-path-module-card',
  host: { class: 'block min-w-0' },
  imports: [RouterLink, TranslatePipe, UiBadge, UiIcon, UiLink],
  template: `
    <div class="relative pl-9 sm:pl-11 min-w-0">
      @if (!isLast()) {
        <span
          aria-hidden="true"
          class="absolute left-[13px] sm:left-[15px] top-11 bottom-[-24px] w-0.5"
          [class.bg-[var(--color-success)]]="module().status === 'Completed'"
          [class.bg-[var(--color-primary)]]="module().status === 'Active'"
          [class.bg-[var(--color-border)]]="module().status === 'Locked'"
        ></span>
      }

      <span
        aria-hidden="true"
        class="absolute left-0 top-5 inline-flex h-7 w-7 sm:h-8 sm:w-8 items-center justify-center rounded-full text-xs font-extrabold shadow-xs"
        [class.bg-[var(--color-success)]]="module().status === 'Completed'"
        [class.text-white]="module().status === 'Completed' || module().status === 'Active'"
        [class.bg-[var(--color-primary)]]="module().status === 'Active'"
        [class.bg-[var(--color-surface-subtle)]]="module().status === 'Locked'"
        [class.text-[var(--color-text-secondary)]]="module().status === 'Locked'"
        [class.border]="module().status === 'Locked'"
        [class.border-[var(--color-border)]]="module().status === 'Locked'"
      >
        @if (module().status === 'Completed') {
          <ll-icon name="check" [size]="14" />
        } @else if (module().status === 'Active') {
          <ll-icon name="play" [size]="13" />
        } @else {
          <ll-icon name="lock" [size]="13" />
        }
      </span>

      <div
        class="rounded-2xl ll-surface-card transition-all overflow-hidden min-w-0"
        [class.!border-[var(--color-primary)]/45]="module().status === 'Active'"
      >
        <div class="p-4 sm:p-6 flex flex-wrap items-center justify-between gap-3 sm:gap-4">
          <button
            type="button"
            (click)="toggleExpanded.emit(module().moduleId)"
            [attr.aria-expanded]="expanded()"
            class="flex-1 min-w-0 text-left space-y-1.5 cursor-pointer"
          >
            <div class="flex flex-wrap items-center gap-2">
              <span class="text-[11px] font-bold uppercase tracking-wider text-[var(--color-text-secondary)]">
                {{ 'path.moduleLabel' | t : { index: module().position } }}
              </span>
              <span class="text-[11px] font-bold tabular-nums text-[var(--color-primary-on-soft)]">
                {{ module().completedLessons }} / {{ module().totalLessons }} {{ 'progress.lessonsShort' | t }}
              </span>
            </div>
            <h3 class="text-sm sm:text-base font-extrabold text-[var(--color-text-primary)] break-words">
              {{ module().title }}
            </h3>
            @if (module().summary) {
              <p class="text-xs text-[var(--color-text-secondary)] line-clamp-2 leading-relaxed">
                {{ module().summary }}
              </p>
            }
          </button>

          <div class="shrink-0 flex items-center gap-2">
            @if (module().status === 'Completed') {
              <ll-badge tone="success">
                <ll-icon name="check" [size]="12" />
                <span>{{ 'path.statusCompleted' | t }}</span>
              </ll-badge>
            } @else if (module().status === 'Active' && module().nextLessonId) {
              <ll-link [to]="['/app/lessons', module().nextLessonId!]" variant="primary" size="sm">
                <ll-icon name="play" [size]="12" />
                <span>{{ 'dashboard.continueCta' | t }}</span>
              </ll-link>
            } @else {
              <ll-badge tone="neutral">
                <ll-icon name="lock" [size]="12" />
                <span>{{ 'path.statusLocked' | t }}</span>
              </ll-badge>
            }
          </div>
        </div>

        @if (expanded()) {
          <ul class="border-t border-[var(--color-border)] divide-y divide-[var(--color-border)] bg-[var(--color-surface-canvas)]/60">
            @for (lesson of module().lessons; track lesson.lessonId) {
              <li>
                <a
                  [routerLink]="['/app/lessons', lesson.lessonId]"
                  class="px-4 sm:px-5 py-3.5 flex items-center justify-between gap-3 hover:bg-[var(--color-primary-soft)]/50 transition-colors"
                >
                  <div class="flex items-center gap-3 min-w-0">
                    <span
                      class="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-full text-[11px] font-extrabold"
                      [class.bg-[var(--color-success)]]="lesson.isCompleted"
                      [class.text-white]="lesson.isCompleted"
                      [class.bg-[var(--color-surface-card)]]="!lesson.isCompleted"
                      [class.border]="!lesson.isCompleted"
                      [class.border-[var(--color-border)]]="!lesson.isCompleted"
                      [class.text-[var(--color-text-secondary)]]="!lesson.isCompleted"
                    >
                      @if (lesson.isCompleted) {
                        <ll-icon name="check" [size]="12" />
                      } @else {
                        {{ lesson.position }}
                      }
                    </span>
                    <div class="min-w-0 space-y-0.5">
                      <div class="text-xs sm:text-sm font-bold text-[var(--color-text-primary)] truncate">
                        {{ lesson.title }}
                      </div>
                      @if (lesson.lexemeCount > 0) {
                        <div class="text-[11px] text-[var(--color-text-secondary)] inline-flex items-center gap-1">
                          <ll-icon name="book-open" [size]="11" />
                          <span>{{ lesson.lexemeCount }} {{ 'path.wordsCountUnit' | t }}</span>
                        </div>
                      }
                    </div>
                  </div>

                  <span class="shrink-0 inline-flex items-center gap-0.5 text-xs font-bold tabular-nums text-[var(--color-primary-on-soft)]">
                    <span>{{ lesson.isCompleted ? '100%' : lesson.progressPercent + '%' }}</span>
                    <ll-icon name="chevron-right" [size]="14" />
                  </span>
                </a>
              </li>
            }
          </ul>
        }
      </div>
    </div>
  `,
})
export class LearningPathModuleCard {
  readonly module = input.required<LearningPathModuleDto>();
  readonly expanded = input(false);
  readonly isLast = input(false);
  readonly toggleExpanded = output<string>();
}
