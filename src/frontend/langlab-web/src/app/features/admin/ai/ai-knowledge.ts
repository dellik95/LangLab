import { rxResource } from '@angular/core/rxjs-interop';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { Component, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { KnowledgeApiService } from '../../../core/ai/knowledge-api.service';
import { UiAlert, UiButton, UiCard, UiIcon, UiStatCard } from '../../../shared/ui';

@Component({
  selector: 'll-ai-knowledge',
  imports: [UiAlert, UiButton, UiStatCard, UiIcon, UiCard, TranslatePipe],
  templateUrl: './ai-knowledge.html',
})
export class AiKnowledge {
  private readonly knowledgeApi = inject(KnowledgeApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly busy = signal(false);
  protected readonly feedbackMessage = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  protected readonly knowledgeStatsResource = rxResource({
    stream: () => this.knowledgeApi.getKnowledgeStats(),
  });

  protected readonly knowledgeStats = computed(() =>
    this.knowledgeStatsResource.hasValue() ? this.knowledgeStatsResource.value() : null,
  );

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
