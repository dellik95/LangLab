import { Component, computed, input, model } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon, type UiIconName } from '../icon/ui-icon';

export type StudyCardMode = 'srs' | 'flashcards' | 'learn' | 'match-grid' | 'blitz';

interface CardModeOption {
  readonly id: StudyCardMode;
  readonly icon: UiIconName;
  readonly labelKey: string;
  readonly minCards: number;
}

const ALL_MODES: readonly CardModeOption[] = [
  { id: 'srs', icon: 'refresh', labelKey: 'vocab.studyModeSrs', minCards: 0 },
  { id: 'flashcards', icon: 'layers', labelKey: 'lesson.cardModeFlashcards', minCards: 1 },
  { id: 'learn', icon: 'brain', labelKey: 'lesson.cardModeLearn', minCards: 3 },
  { id: 'match-grid', icon: 'layout-grid', labelKey: 'lesson.cardModeMatchGrid', minCards: 3 },
  { id: 'blitz', icon: 'flame', labelKey: 'lesson.cardModeBlitz', minCards: 3 },
];

@Component({
  selector: 'll-card-mode-switcher',
  imports: [TranslatePipe, UiIcon],
  template: `
    <div
      role="tablist"
      [attr.aria-label]="'lesson.cardModesLabel' | t"
      class="flex flex-wrap items-center gap-1.5"
    >
      @for (item of visibleModes(); track item.id) {
        @let active = mode() === item.id;
        @let disabled = cardCount() < item.minCards && item.id !== 'srs';
        <button
          type="button"
          role="tab"
          [disabled]="disabled"
          [attr.aria-selected]="active"
          (click)="mode.set(item.id)"
          class="inline-flex items-center gap-1.5 rounded-xl border px-3 py-1.5 text-xs font-extrabold transition-all cursor-pointer disabled:opacity-45 disabled:cursor-not-allowed"
          [class.border-[var(--color-primary)]]="active"
          [class.bg-[var(--color-primary)]]="active"
          [class.text-white]="active"
          [class.border-[var(--color-border)]]="!active"
          [class.bg-[var(--color-surface-canvas)]]="!active"
          [class.text-[var(--color-text-primary)]]="!active"
          [class.hover:border-[var(--color-primary)]/60]="!active && !disabled"
        >
          <ll-icon [name]="item.icon" [size]="14" />
          <span>{{ item.labelKey | t }}</span>
        </button>
      }
    </div>
  `,
})
export class UiCardModeSwitcher {
  readonly mode = model<StudyCardMode>('flashcards');
  readonly includeSrs = input(false);
  readonly cardCount = input(0);

  protected readonly visibleModes = computed(() =>
    this.includeSrs() ? ALL_MODES : ALL_MODES.filter((m) => m.id !== 'srs'),
  );
}
