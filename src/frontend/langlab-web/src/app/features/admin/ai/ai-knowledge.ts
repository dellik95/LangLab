import { DatePipe, DecimalPipe } from '@angular/common';
import { rxResource } from '@angular/core/rxjs-interop';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { Component, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { KnowledgeApiService, type KnowledgeSearchHitDto } from '../../../core/ai/knowledge-api.service';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiInput,
  UiSelect,
  UiStatCard,
} from '../../../shared/ui';

@Component({
  selector: 'll-ai-knowledge',
  imports: [
    DatePipe,
    DecimalPipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiStatCard,
    UiIcon,
    UiInput,
    UiSelect,
    UiCard,
    TranslatePipe,
  ],
  templateUrl: './ai-knowledge.html',
})
export class AiKnowledge {
  private readonly knowledgeApi = inject(KnowledgeApiService);
  private readonly languages = inject(LanguageRegistryStore);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;

  protected readonly busy = signal(false);
  protected readonly searching = signal(false);
  protected readonly searchQuery = signal('');
  protected readonly searchLanguage = this.languages.languageSelection();
  protected readonly languageOptions = this.languages.languageOptions;
  protected readonly searchHits = signal<readonly KnowledgeSearchHitDto[] | null>(null);
  protected readonly searchError = signal<string | null>(null);
  protected readonly feedbackMessage = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  protected readonly knowledgeStatsResource = rxResource({
    stream: () => this.knowledgeApi.getKnowledgeStats(),
  });

  protected readonly knowledgeStats = computed(() =>
    this.knowledgeStatsResource.hasValue() ? this.knowledgeStatsResource.value() : null,
  );

  protected async runRetrievalTest(event?: Event): Promise<void> {
    event?.preventDefault();
    const query = this.searchQuery().trim();
    if (!query || this.searching()) return;
    this.searching.set(true);
    this.searchError.set(null);
    try {
      const hits = await firstValueFrom(
        this.knowledgeApi.searchKnowledge(query, this.searchLanguage(), 6),
      );
      this.searchHits.set(hits);
    } catch (err: unknown) {
      this.searchError.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
      this.searchHits.set([]);
    } finally {
      this.searching.set(false);
    }
  }

  protected async reindexKnowledge(): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.feedbackMessage.set(null);
    try {
      const res = await firstValueFrom(this.knowledgeApi.reindexKnowledge());
      this.knowledgeStatsResource.reload();
      this.feedbackTone.set('success');
      this.feedbackMessage.set(
        this.i18n.translate('notices.indexed', {
          lessons: res.indexedLessons,
          chunks: res.indexedChunks,
          archived: res.archivedLessons,
        }),
      );
    } catch {
      this.feedbackTone.set('error');
      this.feedbackMessage.set(this.i18n.translate('notices.indexFailed'));
    } finally {
      this.busy.set(false);
    }
  }

  reload() {
    this.knowledgeStatsResource.reload();
  }
}
