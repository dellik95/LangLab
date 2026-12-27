import { Component, computed, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import {
  UserWordDto,
  VocabularyDeckDto,
  VocabularyDecksResponseDto,
} from '../../../core/vocabulary/vocabulary.models';
import {
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiIcon,
  UiProgressBar,
  UiStateBox,
} from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { deckColorStyle, deckIconName } from './vocabulary-deck-styles';
import { VocabularyDeckModal } from './vocabulary-deck-modal';

export type VocabularyStudyMode = 'srs' | 'flashcards' | 'learn' | 'match-grid' | 'blitz';

export interface LaunchDeckStudyEvent {
  readonly deckId: string;
  readonly mode: VocabularyStudyMode;
}

@Component({
  selector: 'll-vocabulary-decks-tab',
  host: { class: 'block space-y-6' },
  imports: [
    TranslatePipe,
    UiBadge,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiIcon,
    UiProgressBar,
    UiSpeakButton,
    UiStateBox,
    VocabularyDeckModal,
  ],
  template: `
    @if (selectedDeck(); as deck) {
      <!-- QUIZLET-STYLE MODULE DETAIL VIEW -->
      <div class="space-y-5">
        <div class="flex flex-wrap items-center justify-between gap-3">
          <ll-button variant="ghost" size="sm" (clicked)="selectedDeckId.set(null)">
            <ll-icon name="chevron-left" [size]="15" />
            <span>{{ 'vocab.backToDecks' | t }}</span>
          </ll-button>

          <div class="flex flex-wrap items-center gap-2">
            <ll-button variant="secondary" size="sm" (clicked)="togglePin(deck)">
              <span>{{ deck.isPinned ? '★' : '☆' }}</span>
              <span>{{ (deck.isPinned ? 'vocab.unpinDeck' : 'vocab.pinDeck') | t }}</span>
            </ll-button>
            <ll-button variant="secondary" size="sm" (clicked)="openEditModal(deck)">
              <ll-icon name="edit" [size]="14" />
              <span>{{ 'common.edit' | t }}</span>
            </ll-button>
            <ll-button variant="ghost" size="sm" (clicked)="deckToDelete.set(deck)">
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
                  [class]="deckColorStyle(deck.color).iconBgClass"
                >
                  <ll-icon [name]="deckIconName(deck.icon)" [size]="22" />
                </span>
                <div class="min-w-0 space-y-1">
                  <div class="flex flex-wrap items-center gap-2">
                    <h2 class="text-xl font-extrabold text-[var(--color-text-primary)]">{{ deck.title }}</h2>
                    <ll-badge tone="primary">{{ deck.wordCount }} {{ 'vocab.wordsUnit' | t }}</ll-badge>
                    @if (deck.dueCount > 0) {
                      <ll-badge tone="warm">{{ deck.dueCount }} {{ 'vocab.statusDue' | t }}</ll-badge>
                    }
                  </div>
                  @if (deck.description) {
                    <p class="text-sm text-[var(--color-text-secondary)]">{{ deck.description }}</p>
                  }
                </div>
              </div>

              <div class="w-full sm:w-56">
                <ll-progress-bar
                  [percent]="deck.masteryPercent"
                  [label]="'vocab.deckMasteryLabel' | t"
                  [valueText]="deck.masteredCount + ' / ' + deck.wordCount"
                />
              </div>
            </div>

            <!-- QUIZLET STUDY MODE LAUNCHER STRIP -->
            <div class="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-5 pt-2 border-t border-[var(--color-border)]">
              <button
                type="button"
                [disabled]="deck.wordCount === 0"
                (click)="launchStudy.emit({ deckId: deck.id, mode: 'srs' })"
                class="flex items-center gap-2.5 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3.5 py-3 text-left hover:border-[var(--color-primary)] hover:bg-[var(--color-primary-soft)]/30 transition-all cursor-pointer disabled:opacity-50"
              >
                <span class="text-lg" aria-hidden="true">🔄</span>
                <div class="min-w-0">
                  <div class="text-xs font-extrabold text-[var(--color-text-primary)]">{{ 'vocab.studyModeSrs' | t }}</div>
                  <div class="text-[11px] text-[var(--color-text-secondary)] truncate">FSRS-5</div>
                </div>
              </button>

              <button
                type="button"
                [disabled]="deck.wordCount === 0"
                (click)="launchStudy.emit({ deckId: deck.id, mode: 'flashcards' })"
                class="flex items-center gap-2.5 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3.5 py-3 text-left hover:border-[var(--color-primary)] hover:bg-[var(--color-primary-soft)]/30 transition-all cursor-pointer disabled:opacity-50"
              >
                <span class="text-lg" aria-hidden="true">🃏</span>
                <div class="min-w-0">
                  <div class="text-xs font-extrabold text-[var(--color-text-primary)]">{{ 'lesson.cardModeFlashcards' | t }}</div>
                  <div class="text-[11px] text-[var(--color-text-secondary)] truncate">{{ 'vocab.studyModeFlipHint' | t }}</div>
                </div>
              </button>

              <button
                type="button"
                [disabled]="deck.wordCount < 3"
                (click)="launchStudy.emit({ deckId: deck.id, mode: 'learn' })"
                class="flex items-center gap-2.5 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3.5 py-3 text-left hover:border-[var(--color-primary)] hover:bg-[var(--color-primary-soft)]/30 transition-all cursor-pointer disabled:opacity-50"
              >
                <span class="text-lg" aria-hidden="true">🧠</span>
                <div class="min-w-0">
                  <div class="text-xs font-extrabold text-[var(--color-text-primary)]">{{ 'lesson.cardModeLearn' | t }}</div>
                  <div class="text-[11px] text-[var(--color-text-secondary)] truncate">{{ 'vocab.studyModeLearnHint' | t }}</div>
                </div>
              </button>

              <button
                type="button"
                [disabled]="deck.wordCount < 3"
                (click)="launchStudy.emit({ deckId: deck.id, mode: 'match-grid' })"
                class="flex items-center gap-2.5 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3.5 py-3 text-left hover:border-[var(--color-primary)] hover:bg-[var(--color-primary-soft)]/30 transition-all cursor-pointer disabled:opacity-50"
              >
                <span class="text-lg" aria-hidden="true">⚡</span>
                <div class="min-w-0">
                  <div class="text-xs font-extrabold text-[var(--color-text-primary)]">{{ 'lesson.cardModeMatchGrid' | t }}</div>
                  <div class="text-[11px] text-[var(--color-text-secondary)] truncate">{{ 'vocab.studyModeMatchHint' | t }}</div>
                </div>
              </button>

              <button
                type="button"
                [disabled]="deck.wordCount < 3"
                (click)="launchStudy.emit({ deckId: deck.id, mode: 'blitz' })"
                class="flex items-center gap-2.5 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3.5 py-3 text-left hover:border-[var(--color-primary)] hover:bg-[var(--color-primary-soft)]/30 transition-all cursor-pointer disabled:opacity-50"
              >
                <span class="text-lg" aria-hidden="true">🔥</span>
                <div class="min-w-0">
                  <div class="text-xs font-extrabold text-[var(--color-text-primary)]">{{ 'lesson.cardModeBlitz' | t }}</div>
                  <div class="text-[11px] text-[var(--color-text-secondary)] truncate">{{ 'vocab.studyModeBlitzHint' | t }}</div>
                </div>
              </button>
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
            <ll-button size="sm" (clicked)="addNewWordToDeck.emit(deck.id)">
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
                <input
                  type="search"
                  [value]="pickerSearch()"
                  (input)="pickerSearch.set($any($event.target).value)"
                  [placeholder]="'vocab.searchPlaceholder' | t"
                  class="w-full sm:w-64 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3 py-1.5 text-xs text-[var(--color-text-primary)] focus:border-[var(--color-primary)] focus:outline-none"
                />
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
                      <ll-button size="sm" variant="secondary" [disabled]="busy()" (clicked)="addWordToDeck(deck.id, w.id)">
                        + {{ 'vocab.addToDeckShort' | t }}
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
                      <ll-badge tone="success">✓ {{ 'vocab.statusMastered' | t }}</ll-badge>
                    } @else if (word.isDue) {
                      <ll-badge tone="warm">{{ 'vocab.statusDue' | t }}</ll-badge>
                    }
                    <button
                      type="button"
                      (click)="removeWordFromDeck(deck.id, word.id)"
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
      </div>
    } @else {
      <!-- QUIZLET-STYLE MODULES GRID -->
      <div class="flex flex-wrap items-center justify-between gap-3">
        <div class="space-y-0.5">
          <h2 class="text-lg font-extrabold text-[var(--color-text-primary)]">
            {{ 'vocab.decksHubTitle' | t }}
          </h2>
          <p class="text-xs text-[var(--color-text-secondary)]">
            {{ 'vocab.decksHubSubtitle' | t : { decks: decks().length, unassigned: unassignedCount() } }}
          </p>
        </div>

        <div class="flex flex-wrap items-center gap-2">
          @if (unassignedCount() > 0) {
            <ll-button variant="secondary" size="sm" [loading]="autoOrganizing()" (clicked)="onAutoOrganize()">
              <ll-icon name="sparkles" [size]="14" />
              <span>{{ 'vocab.autoOrganizeBtn' | t }}</span>
            </ll-button>
          }
          <ll-button size="sm" (clicked)="openCreateModal()">
            <ll-icon name="plus" [size]="14" />
            <span>{{ 'vocab.createDeckBtn' | t }}</span>
          </ll-button>
        </div>
      </div>

      @if (loading() && !decksResponse()) {
        <ll-state-box kind="loading" [title]="'common.loading' | t" />
      } @else if (decks().length === 0) {
        <ll-card padding="lg">
          <div class="max-w-lg mx-auto text-center space-y-4 py-4">
            <div class="mx-auto inline-flex h-14 w-14 items-center justify-center rounded-2xl bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]">
              <ll-icon name="layers" [size]="26" />
            </div>
            <h3 class="text-lg font-extrabold text-[var(--color-text-primary)]">
              {{ 'vocab.noDecksTitle' | t }}
            </h3>
            <p class="text-sm text-[var(--color-text-secondary)]">
              {{ 'vocab.noDecksDesc' | t }}
            </p>
            <div class="flex flex-wrap justify-center gap-2.5 pt-1">
              <ll-button (clicked)="openCreateModal()">
                <ll-icon name="plus" [size]="15" />
                <span>{{ 'vocab.createDeckBtn' | t }}</span>
              </ll-button>
              @if (unassignedCount() > 0) {
                <ll-button variant="secondary" [loading]="autoOrganizing()" (clicked)="onAutoOrganize()">
                  <ll-icon name="sparkles" [size]="15" />
                  <span>{{ 'vocab.autoOrganizeBtn' | t }}</span>
                </ll-button>
              }
            </div>
          </div>
        </ll-card>
      } @else {
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          @for (deck of decks(); track deck.id) {
            <div class="rounded-3xl border border-[var(--color-border)] bg-[var(--color-surface-card)] overflow-hidden shadow-2xs hover:border-[var(--color-primary)]/60 hover:shadow-md transition-all flex flex-col">
              <div class="h-1.5 w-full" [class]="deckColorStyle(deck.color).barClass"></div>

              <div class="p-5 flex-1 flex flex-col justify-between space-y-4">
                <div class="space-y-3">
                  <div class="flex items-start justify-between gap-2">
                    <button
                      type="button"
                      (click)="selectedDeckId.set(deck.id)"
                      class="flex items-start gap-3 text-left min-w-0 flex-1 cursor-pointer group"
                    >
                      <span
                        class="inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-2xl"
                        [class]="deckColorStyle(deck.color).iconBgClass"
                      >
                        <ll-icon [name]="deckIconName(deck.icon)" [size]="18" />
                      </span>
                      <div class="min-w-0">
                        <h3 class="text-base font-extrabold text-[var(--color-text-primary)] group-hover:text-[var(--color-primary)] truncate transition-colors">
                          {{ deck.title }}
                        </h3>
                        <div class="flex flex-wrap items-center gap-1.5 mt-0.5 text-xs text-[var(--color-text-secondary)]">
                          <span>{{ deck.wordCount }} {{ 'vocab.wordsUnit' | t }}</span>
                          @if (deck.dueCount > 0) {
                            <span>·</span>
                            <span class="font-bold text-[var(--color-accent-warm-text)]">
                              {{ deck.dueCount }} {{ 'vocab.statusDue' | t }}
                            </span>
                          }
                        </div>
                      </div>
                    </button>

                    <button
                      type="button"
                      (click)="togglePin(deck)"
                      [attr.aria-pressed]="deck.isPinned"
                      [attr.aria-label]="'vocab.pinDeck' | t"
                      class="text-base leading-none p-1 cursor-pointer"
                      [class.text-[var(--color-accent-warm)]]="deck.isPinned"
                      [class.text-[var(--color-border)]]="!deck.isPinned"
                    >
                      {{ deck.isPinned ? '★' : '☆' }}
                    </button>
                  </div>

                  @if (deck.description) {
                    <p class="text-xs text-[var(--color-text-secondary)] line-clamp-2">
                      {{ deck.description }}
                    </p>
                  }

                  @if (deck.previewWords.length > 0) {
                    <div class="flex flex-wrap gap-1.5">
                      @for (pw of deck.previewWords; track pw) {
                        <span
                          class="rounded-lg bg-[var(--color-surface-canvas)] border border-[var(--color-border)] px-2 py-0.5 text-[11px] font-semibold text-[var(--color-text-primary)]"
                          [attr.lang]="activeLanguage()"
                        >
                          {{ pw }}
                        </span>
                      }
                    </div>
                  }

                  <ll-progress-bar
                    [percent]="deck.masteryPercent"
                    [label]="'vocab.deckMasteryLabel' | t"
                    [valueText]="deck.masteryPercent + '%'"
                  />
                </div>

                <div class="flex flex-wrap items-center gap-2 pt-3 border-t border-[var(--color-border)]">
                  <ll-button
                    size="sm"
                    [disabled]="deck.wordCount === 0"
                    (clicked)="launchStudy.emit({ deckId: deck.id, mode: deck.wordCount >= 3 ? 'learn' : 'flashcards' })"
                  >
                    <ll-icon name="play" [size]="13" />
                    <span>{{ 'vocab.studyDeckBtn' | t }}</span>
                  </ll-button>
                  <ll-button
                    size="sm"
                    variant="secondary"
                    (clicked)="selectedDeckId.set(deck.id)"
                  >
                    <span>{{ 'vocab.openDeckBtn' | t }}</span>
                  </ll-button>
                </div>
              </div>
            </div>
          }
        </div>
      }
    }

    <ll-vocabulary-deck-modal
      [(open)]="deckModalOpen"
      [activeLanguage]="activeLanguage()"
      [editingDeck]="editingDeck()"
      (saved)="onDeckSaved()"
    />

    <ll-confirm-dialog
      [open]="deckToDelete() !== null"
      [title]="'vocab.deleteDeckTitle' | t"
      [message]="'vocab.deleteDeckConfirm' | t"
      [confirmLabel]="'common.delete' | t"
      [destructive]="true"
      [loading]="busy()"
      (confirmed)="confirmDeleteDeck()"
      (cancelled)="deckToDelete.set(null)"
    />
  `,
})
export class VocabularyDecksTab {
  private readonly vocabApi = inject(VocabularyApiService);

  readonly activeLanguage = input.required<string>();
  readonly decksResponse = input<VocabularyDecksResponseDto | null>(null);
  readonly allWords = input<readonly UserWordDto[]>([]);
  readonly loading = input(false);

  readonly changed = output<string | null>();
  readonly errorOccurred = output<string>();
  readonly launchStudy = output<LaunchDeckStudyEvent>();
  readonly addNewWordToDeck = output<string>();

  protected readonly deckColorStyle = deckColorStyle;
  protected readonly deckIconName = deckIconName;

  protected readonly selectedDeckId = signal<string | null>(null);
  protected readonly deckModalOpen = signal(false);
  protected readonly editingDeck = signal<VocabularyDeckDto | null>(null);
  protected readonly deckToDelete = signal<VocabularyDeckDto | null>(null);
  protected readonly showWordPicker = signal(false);
  protected readonly pickerSearch = signal('');
  protected readonly busy = signal(false);
  protected readonly autoOrganizing = signal(false);

  protected readonly decks = computed(() => this.decksResponse()?.decks ?? []);
  protected readonly unassignedCount = computed(() => this.decksResponse()?.unassignedWordsCount ?? 0);

  protected readonly selectedDeck = computed(() => {
    const id = this.selectedDeckId();
    return id ? this.decks().find((d) => d.id === id) ?? null : null;
  });

  protected readonly deckWords = computed(() => {
    const id = this.selectedDeckId();
    if (!id) return [];
    return this.allWords().filter((w) => w.deckIds?.includes(id));
  });

  protected readonly availableWordsToAdd = computed(() => {
    const id = this.selectedDeckId();
    if (!id) return [];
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

  protected openCreateModal(): void {
    this.editingDeck.set(null);
    this.deckModalOpen.set(true);
  }

  protected openEditModal(deck: VocabularyDeckDto): void {
    this.editingDeck.set(deck);
    this.deckModalOpen.set(true);
  }

  protected onDeckSaved(): void {
    this.changed.emit('vocab.deckSaved');
  }

  protected async togglePin(deck: VocabularyDeckDto): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.vocabApi.updateDeck(deck.id, { isPinned: !deck.isPinned }));
      this.changed.emit(null);
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    } finally {
      this.busy.set(false);
    }
  }

  protected async addWordToDeck(deckId: string, wordId: string): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.vocabApi.addWordsToDeck(deckId, [wordId]));
      this.changed.emit(null);
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    } finally {
      this.busy.set(false);
    }
  }

  protected async removeWordFromDeck(deckId: string, wordId: string): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.vocabApi.removeWordFromDeck(deckId, wordId));
      this.changed.emit(null);
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    } finally {
      this.busy.set(false);
    }
  }

  protected async confirmDeleteDeck(): Promise<void> {
    const deck = this.deckToDelete();
    if (!deck || this.busy()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.vocabApi.deleteDeck(deck.id, this.activeLanguage()));
      this.deckToDelete.set(null);
      if (this.selectedDeckId() === deck.id) {
        this.selectedDeckId.set(null);
      }
      this.changed.emit('vocab.deckDeleted');
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    } finally {
      this.busy.set(false);
    }
  }

  protected async onAutoOrganize(): Promise<void> {
    if (this.autoOrganizing()) return;
    this.autoOrganizing.set(true);
    try {
      await firstValueFrom(this.vocabApi.autoOrganizeDecks(this.activeLanguage()));
      this.changed.emit('vocab.decksAutoOrganized');
    } catch {
      this.errorOccurred.emit('common.errorGeneric');
    } finally {
      this.autoOrganizing.set(false);
    }
  }
}
