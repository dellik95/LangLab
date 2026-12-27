import { Component, computed, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { PluralPipe } from '../../../core/i18n/plural.pipe';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import {
  UserWordDto,
  VocabularyDeckDto,
  VocabularyDecksResponseDto,
} from '../../../core/vocabulary/vocabulary.models';
import {
  type StudyCardMode,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiIcon,
  UiProgressBar,
  UiStateBox,
} from '../../../shared/ui';
import { VocabularyDeckDetail } from './vocabulary-deck-detail';
import { deckColorStyle, deckIconName } from './vocabulary-deck-styles';
import { VocabularyDeckModal } from './vocabulary-deck-modal';

export type VocabularyStudyMode = StudyCardMode;

export interface LaunchDeckStudyEvent {
  readonly deckId: string;
  readonly mode: VocabularyStudyMode;
}

@Component({
  selector: 'll-vocabulary-decks-tab',
  host: { class: 'block space-y-6' },
  imports: [
    PluralPipe,
    TranslatePipe,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiIcon,
    UiProgressBar,
    UiStateBox,
    VocabularyDeckDetail,
    VocabularyDeckModal,
  ],
  template: `
    @if (selectedDeck(); as deck) {
      <ll-vocabulary-deck-detail
        [deck]="deck"
        [activeLanguage]="activeLanguage()"
        [allWords]="allWords()"
        [busy]="busy()"
        (back)="selectedDeckId.set(null)"
        (pinToggled)="togglePin($event)"
        (editRequested)="openEditModal($event)"
        (deleteRequested)="deckToDelete.set($event)"
        (addWordRequested)="addWordToDeck(deck.id, $event)"
        (removeWordRequested)="removeWordFromDeck(deck.id, $event)"
        (addNewWordRequested)="addNewWordToDeck.emit($event)"
        (launchStudy)="launchStudy.emit($event)"
      />
    } @else {
      <!-- Quizlet-style Modules Grid -->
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
                          <span>{{ deck.wordCount | plural : 'word' }}</span>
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
  protected readonly busy = signal(false);
  protected readonly autoOrganizing = signal(false);

  protected readonly decks = computed(() => this.decksResponse()?.decks ?? []);
  protected readonly unassignedCount = computed(() => this.decksResponse()?.unassignedWordsCount ?? 0);

  protected readonly selectedDeck = computed(() => {
    const id = this.selectedDeckId();
    return id ? this.decks().find((d) => d.id === id) ?? null : null;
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
