import { rxResource } from '@angular/core/rxjs-interop';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import { LessonLexemeItemDto } from '../../core/vocabulary/vocabulary.models';
import { UiAlert, UiButton, UiIcon, UiPageHeader, UiStatCard, UiTabItem, UiTabs } from '../../shared/ui';
import { VocabularyAddWordModal } from './components/vocabulary-add-word-modal';
import { VocabularyDictionaryTab } from './components/vocabulary-dictionary-tab';
import { VocabularyFlashcardsTab } from './components/vocabulary-flashcards-tab';
import { VocabularyListsTab } from './components/vocabulary-lists-tab';

@Component({
  selector: 'll-vocabulary-page',
  imports: [
    TranslatePipe,
    UiAlert,
    UiButton,
    UiIcon,
    UiPageHeader,
    UiStatCard,
    UiTabs,
    VocabularyAddWordModal,
    VocabularyDictionaryTab,
    VocabularyFlashcardsTab,
    VocabularyListsTab,
  ],
  templateUrl: './vocabulary-page.html',
})
export class VocabularyPage {
  private readonly vocabApi = inject(VocabularyApiService);
  protected readonly sessionStore = inject(SessionStore);
  private readonly i18n = inject(I18nStore);

  protected readonly activeTab = signal<string>('dictionary');
  protected readonly refreshTick = signal(0);
  protected readonly showAddForm = signal(false);
  protected readonly importingStarter = signal(false);
  protected readonly actionNotice = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);

  protected readonly searchQuery = signal('');
  protected readonly levelFilter = signal<string | null>(null);
  protected readonly statusFilter = signal<string | null>(null);
  protected readonly favoritesOnly = signal(false);

  protected readonly activeLanguage = computed(
    () => this.sessionStore.user()?.activeTargetLanguage ?? 'es',
  );

  protected readonly dictionaryResource = resource({
    params: () => ({
      language: this.activeLanguage(),
      q: this.searchQuery().trim() || null,
      level: this.levelFilter(),
      status: this.statusFilter(),
      favoritesOnly: this.favoritesOnly(),
      tick: this.refreshTick(),
    }),
    loader: ({ params }) => firstValueFrom(this.vocabApi.getDictionary(params)),
  });

  protected readonly dueQueueResource = rxResource({
    params: () =>
      this.activeTab() === 'flashcards' && this.sessionStore.hasSrsFlashcards()
        ? {
            language: this.activeLanguage(),
            tick: this.refreshTick(),
          }
        : undefined,
    stream: ({ params }) => this.vocabApi.getDueReviews(params.language, 20),
  });

  protected readonly curatedLexemesResource = rxResource({
    params: () => this.activeTab() === 'lists'
      ? { language: this.activeLanguage(), tick: this.refreshTick() } : undefined,
    stream: ({ params }) => this.vocabApi.getCuratedLexemes(params.language),
  });

  protected readonly dictionary = computed(() => this.dictionaryResource.value() ?? null);
  protected readonly dueQueue = computed(() => this.dueQueueResource.hasValue() ? this.dueQueueResource.value() : null);
  protected readonly curatedLexemes = computed<readonly LessonLexemeItemDto[]>(
    () => this.curatedLexemesResource.hasValue() ? this.curatedLexemesResource.value() : [],
  );

  protected readonly tabs = computed<readonly UiTabItem[]>(() => {
    const items: UiTabItem[] = [
      { id: 'dictionary', icon: '📖', label: this.i18n.translate('vocab.tabDictionary') },
    ];
    if (this.sessionStore.hasSrsFlashcards()) {
      items.push({
        id: 'flashcards',
        icon: '🗂️',
        label: this.i18n.translate('vocab.tabFlashcards'),
        badge: this.dueQueue()?.totalDueCount ?? this.dictionary()?.summary.dueCount ?? 0,
      });
    }
    items.push({ id: 'lists', icon: '✨', label: this.i18n.translate('vocab.tabWordLists') });
    return items;
  });

  protected onTabChange(tabId: string): void {
    this.activeTab.set(tabId);
    this.actionNotice.set(null);
    this.actionError.set(null);
  }

  protected onDictionaryChanged(noticeKey: string | null): void {
    this.actionError.set(null);
    if (noticeKey) {
      this.actionNotice.set(noticeKey);
    }
    this.refreshTick.update((t) => t + 1);
  }

  protected onError(errorKey: string): void {
    this.actionError.set(errorKey);
  }

  protected async onImportStarterPack(): Promise<void> {
    if (this.importingStarter()) return;
    this.importingStarter.set(true);
    this.actionError.set(null);
    try {
      await firstValueFrom(this.vocabApi.importStarterPack(this.activeLanguage()));
      this.actionNotice.set('vocab.starterImported');
      this.refreshTick.update((t) => t + 1);
    } catch {
      this.actionError.set('common.errorGeneric');
    } finally {
      this.importingStarter.set(false);
    }
  }

  protected async onSaveCuratedLexeme(lex: LessonLexemeItemDto): Promise<void> {
    if (lex.savedUserWordId) return;
    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          lexemeId: lex.lexemeId,
          sourceType: 'StarterPack',
        }),
      );
      this.actionNotice.set('vocab.wordAdded');
      this.refreshTick.update((t) => t + 1);
    } catch {
      this.actionError.set('common.errorGeneric');
    }
  }
}
