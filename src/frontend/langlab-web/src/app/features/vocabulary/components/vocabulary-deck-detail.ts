import { Component, computed, input, output, signal } from '@angular/core';
import { PluralPipe } from '../../../core/i18n/plural.pipe';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UserWordDto, VocabularyDeckDto } from '../../../core/vocabulary/vocabulary.models';
import {
  type StudyCardMode,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  type UiIconName,
  UiProgressBar,
  UiStateBox,
} from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { deckColorStyle, deckIconName } from './vocabulary-deck-styles';

interface StudyLauncherOption {
  readonly mode: StudyCardMode;
  readonly icon: UiIconName;
  readonly titleKey: string;
  readonly subtitleKey: string | null;
  readonly staticSubtitle?: string;
  readonly minWords: number;
}

const STUDY_LAUNCHERS: readonly StudyLauncherOption[] = [
  { mode: 'srs', icon: 'refresh', titleKey: 'vocab.studyModeSrs', subtitleKey: null, staticSubtitle: 'FSRS-5', minWords: 1 },
  { mode: 'flashcards', icon: 'layers', titleKey: 'lesson.cardModeFlashcards', subtitleKey: 'vocab.studyModeFlipHint', minWords: 1 },
  { mode: 'learn', icon: 'brain', titleKey: 'lesson.cardModeLearn', subtitleKey: 'vocab.studyModeLearnHint', minWords: 3 },
  { mode: 'match-grid', icon: 'layout-grid', titleKey: 'lesson.cardModeMatchGrid', subtitleKey: 'vocab.studyModeMatchHint', minWords: 3 },
  { mode: 'blitz', icon: 'flame', titleKey: 'lesson.cardModeBlitz', subtitleKey: 'vocab.studyModeBlitzHint', minWords: 3 },
];

@Component({
  selector: 'll-vocabulary-deck-detail',
  host: { class: 'block space-y-5' },
  imports: [
    PluralPipe,
    TranslatePipe,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    UiProgressBar,
    UiSpeakButton,
    UiStateBox,
  ],
  template: `
    <div class="flex flex-wrap items-center justify-between gap-3">
      <ll-button variant="ghost" size="sm" (clicked)="back.emit()">
        <ll-icon name="chevron-left" [size]="15" />
        <span>{{ 'vocab.backToDecks' | t }}</span>
      </ll-button>

      <div class="flex flex-wrap items-center gap-2">
        <ll-button variant="secondary" size="sm" (clicked)="pinToggled.emit(deck())">
          <span>{{ deck().isPinned ? '★' : '☆' }}</span>
          <span>{{ (deck().isPinned ? 'vocab.unpinDeck' : 'vocab.pinDeck') | t }}</span>
        </ll-button>
        <ll-button variant="secondary" size="sm" (clicked)="editRequested.emit(deck())">
          <ll-icon name="edit" [size]="14" />
          <span>{{ 'common.edit' | t }}</span>
        </ll-button>
        <ll-button
          variant="ghost"
          size="sm"
          [ariaLabel]="'common.delete' | t"
          (clicked)="deleteRequested.emit(deck())"
        >
          <ll-icon name="trash" [size]="14" class="text-[var(--color-danger)]" />
        </ll-button>
      </div>
    </div>

    <ll-card>
      <div class="space-y-5">
        <div class="flex flex-wrap items-start justify-between gap-4">
          <div class="flex items-start gap-3.5 min-w-0">
            <span
              class="inline-flex h-12 w-12 shrink-0 items-center justify-center rounded-2xl"
              [class]="deckColorStyle(deck().color).iconBgClass"
            >
              <ll-icon [name]="deckIconName(deck().icon)" [size]="22" />
            </span>
            <div class="min-w-0 space-y-1">
              <div class="flex flex-wrap items-center gap-2">
                <h2 class="text-xl font-extrabold text-[var(--color-text-primary)]">{{ deck().title }}</h2>
                <ll-badge tone="primary">{{ deck().wordCount | plural : 'word' }}</ll-badge>
                @if (deck().dueCount > 0) {
                  <ll-badge tone="warm">{{ deck().dueCount }} {{ 'vocab.statusDue' | t }}</ll-badge>
                }
              </div>
              @if (deck().description) {
                <p class="text-sm text-[var(--color-text-secondary)]">{{ deck().description }}</p>
              }
            </div>
          </div>

          <div class="w-full sm:w-56">
            <ll-progress-bar
              [percent]="deck().masteryPercent"
              [label]="'vocab.deckMasteryLabel' | t"
              [valueText]="deck().masteredCount + ' / ' + deck().wordCount"
            />
          </div>
        </div>

        <!-- Quizlet Study Mode Launcher Strip -->
        <div class="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-5 pt-2 border-t border-[var(--color-border)]">
          @for (item of launchers; track item.mode) {
            <button
              type="button"
              [disabled]="deck().wordCount < item.minWords"
              (click)="launchStudy.emit({ deckId: deck().id, mode: item.mode })"
              class="flex items-center gap-2.5 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3.5 py-3 text-left hover:border-[var(--color-primary)] hover:bg-[var(--color-primary-soft)]/30 transition-all cursor-pointer disabled:opacity-50"
            >
              <span
                class="inline-flex h-8 w-8 shrink-0 items-center justify-center rounded-xl bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]"
                aria-hidden="true"
              >
                <ll-icon [name]="item.icon" [size]="16" />
              </span>
              <div class="min-w-0">
                <div class="text-xs font-extrabold text-[var(--color-text-primary)]">{{ item.titleKey | t }}</div>
                <div class="text-[11px] text-[var(--color-text-secondary)] truncate">
                  {{ item.subtitleKey ? (item.subtitleKey | t) : item.staticSubtitle }}
                </div>
              </div>
            </button>
          }
        </div>
      </div>
    </ll-card>

    <!-- Words inside this module + Add words picker -->
    <div class="flex flex-wrap items-center justify-between gap-3">
      <h3 class="text-base font-extrabold text-[var(--color-text-primary)]">
        {{ 'vocab.deckWordsHeading' | t }} ({{ deckWords().length }})
      </h3>
      <div class="flex flex-wrap items-center gap-2">
        <ll-button variant="secondary" size="sm" (clicked)="showWordPicker.set(!showWordPicker())">
          <ll-icon name="layers" [size]="14" />
          <span>{{ 'vocab.addExistingWordsBtn' | t }}</span>
        </ll-button>
        <ll-button size="sm" (clicked)="addNewWordRequested.emit(deck().id)">
          <ll-icon name="plus" [size]="14" />
          <span>{{ 'vocab.addWordBtn' | t }}</span>
        </ll-button>
      </div>
    </div>

    @if (showWordPicker()) {
      <ll-card>
        <div class="space-y-3">
          <div class="flex flex-wrap items-center justify-between gap-2">
            <span class="text-sm font-extrabold text-[var(--color-text-primary)]">
              {{ 'vocab.pickWordsToAddTitle' | t }}
            </span>
            <div class="flex flex-wrap items-center gap-2 w-full sm:w-auto">
              <input
                type="search"
                [value]="pickerSearch()"
                (input)="pickerSearch.set($any($event.target).value)"
                [placeholder]="'vocab.searchPlaceholder' | t"
                class="flex-1 sm:w-72 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3 py-1.5 text-xs text-[var(--color-text-primary)] focus:border-[var(--color-primary)] focus:outline-none"
              />
              <ll-button size="sm" variant="ghost" (clicked)="showWordPicker.set(false)">
                {{ 'common.close' | t }}
              </ll-button>
            </div>
          </div>

          @if (availableWordsToAdd().length === 0) {
            <p class="text-xs text-[var(--color-text-secondary)] py-2">
              {{ 'vocab.noAvailableWordsToAdd' | t }}
            </p>
          } @else {
            <div class="max-h-60 overflow-y-auto divide-y divide-[var(--color-border)]">
              @for (w of availableWordsToAdd(); track w.id) {
                <div class="py-2 flex items-center justify-between gap-3">
                  <div class="min-w-0">
                    <span class="text-sm font-bold text-[var(--color-text-primary)]" [attr.lang]="activeLanguage()">
                      {{ w.lemma }}
                    </span>
                    <span class="mx-2 text-[var(--color-text-muted)]">—</span>
                    <span class="text-xs text-[var(--color-text-secondary)]">{{ w.translation }}</span>
                  </div>
                  <ll-button size="sm" variant="secondary" [disabled]="busy()" (clicked)="addWordRequested.emit(w.id)">
                    <ll-icon name="plus" [size]="13" />
                    <span>{{ 'vocab.addToDeckShort' | t }}</span>
                  </ll-button>
                </div>
              }
            </div>
          }
        </div>
      </ll-card>
    }

    @if (deckWords().length === 0) {
      <ll-state-box
        kind="empty"
        [title]="'vocab.emptyDeckTitle' | t"
        [description]="'vocab.emptyDeckDesc' | t"
        [actionLabel]="'vocab.addExistingWordsBtn' | t"
        (action)="showWordPicker.set(true)"
      />
    } @else {
      <ll-card>
        <ul class="divide-y divide-[var(--color-border)]">
          @for (word of deckWords(); track word.id) {
            <li class="py-3 first:pt-0 last:pb-0 flex flex-wrap items-center justify-between gap-3">
              <div class="flex items-center gap-3 min-w-0 flex-1">
                <ll-speak-button
                  [text]="word.lemma"
                  [lang]="word.targetLanguage || activeLanguage()"
                  size="sm"
                  [ariaLabel]="('lesson.listen' | t) + ': ' + word.lemma"
                />
                <div class="min-w-0">
                  <div class="flex flex-wrap items-center gap-2">
                    <span class="text-sm font-extrabold text-[var(--color-text-primary)]" [attr.lang]="activeLanguage()">
                      {{ word.lemma }}
                    </span>
                    @if (word.pronunciationIpa) {
                      <span class="text-xs font-mono text-[var(--color-text-secondary)]">{{ word.pronunciationIpa }}</span>
                    }
                  </div>
                  <p class="text-xs text-[var(--color-text-secondary)]">{{ word.translation }}</p>
                </div>
              </div>
              <div class="flex items-center gap-2 shrink-0">
                @if (word.isMastered) {
                  <ll-badge tone="success">
                    <ll-icon name="check" [size]="12" />
                    <span>{{ 'vocab.statusMastered' | t }}</span>
                  </ll-badge>
                } @else if (word.isDue) {
                  <ll-badge tone="warm">{{ 'vocab.statusDue' | t }}</ll-badge>
                }
                <button
                  type="button"
                  (click)="removeWordRequested.emit(word.id)"
                  [disabled]="busy()"
                  [attr.aria-label]="'vocab.removeFromDeck' | t"
                  class="inline-flex h-8 w-8 items-center justify-center rounded-lg border border-[var(--color-border)] text-[var(--color-text-secondary)] hover:text-[var(--color-danger)] hover:border-[var(--color-danger)] transition-colors cursor-pointer"
                >
                  <ll-icon name="x" [size]="14" />
                </button>
              </div>
            </li>
          }
        </ul>
      </ll-card>
    }
  `,
})
export class VocabularyDeckDetail {
  readonly deck = input.required<VocabularyDeckDto>();
  readonly activeLanguage = input.required<string>();
  readonly allWords = input<readonly UserWordDto[]>([]);
  readonly busy = input(false);

  readonly back = output<void>();
  readonly pinToggled = output<VocabularyDeckDto>();
  readonly editRequested = output<VocabularyDeckDto>();
  readonly deleteRequested = output<VocabularyDeckDto>();
  readonly addWordRequested = output<string>();
  readonly removeWordRequested = output<string>();
  readonly addNewWordRequested = output<string>();
  readonly launchStudy = output<{ readonly deckId: string; readonly mode: StudyCardMode }>();

  protected readonly deckColorStyle = deckColorStyle;
  protected readonly deckIconName = deckIconName;
  protected readonly launchers = STUDY_LAUNCHERS;

  protected readonly showWordPicker = signal(false);
  protected readonly pickerSearch = signal('');

  protected readonly deckWords = computed(() => {
    const id = this.deck().id;
    return this.allWords().filter((w) => w.deckIds?.includes(id));
  });

  protected readonly availableWordsToAdd = computed(() => {
    const id = this.deck().id;
    const q = this.pickerSearch().trim().toLowerCase();
    return this.allWords()
      .filter((w) => !w.deckIds?.includes(id))
      .filter(
        (w) =>
          !q ||
          w.lemma.toLowerCase().includes(q) ||
          w.translation.toLowerCase().includes(q),
      )
      .slice(0, 30);
  });
}
