import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { SessionStore, ENTITLEMENT_KEYS } from '../../../core/session/session.store';
import { RouterLink } from '@angular/router';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { KnowledgeApiService, ExplainAndPracticeWorkflowResponse } from '../../../core/ai/knowledge-api.service';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiInput } from '../../../shared/ui';

@Component({
  selector: 'll-ai-rag-workflow-panel',
  imports: [RouterLink, TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiInput],
  template: `
    <ll-card>
      <div class="space-y-4">
        <div class="flex flex-wrap items-center justify-between gap-2">
          <div class="flex items-center gap-2">
            <ll-icon name="sparkles" [size]="18" class="text-[var(--color-primary)]" />
            <h3 class="text-sm font-extrabold text-[var(--color-text-primary)]">
              {{ (searchOnly() ? 'm4.lessonSearch' : 'm4.ragWorkflowTitle') | t }}
            </h3>
          </div>
        </div>

        @if (!searchOnly()) {
        <p class="text-xs text-[var(--color-text-secondary)]">
          {{ 'm4.ragWorkflowSubtitle' | t }}
        </p>
        }

        <div class="flex flex-wrap items-center gap-2">
          <div class="flex-1 min-w-[220px]">
            <ll-input
              size="sm"
              [(value)]="topicQuery"
              [placeholder]="'m4.ragWorkflowPlaceholder' | t"
              icon="search"
            />
          </div>
          <ll-button
            size="sm"
            variant="primary"
            [loading]="running()"
            [disabled]="!level() || topicQuery().trim().length < 3"
            (clicked)="runWorkflow()"
          >
            <ll-icon name="rocket" [size]="14" />
            {{ (searchOnly() ? 'm4.findLessons' : 'm4.ragRunWorkflowBtn') | t }}
          </ll-button>
        </div>

        @if (error(); as err) {
          <ll-alert tone="error" [message]="err" />
        }

        @if (result(); as res) {
          <div class="space-y-3 pt-2 border-t border-[var(--color-border)]">
            @if (res.status !== 'SearchOnly') {
            <div class="flex flex-wrap items-center gap-2 text-xs">
              <ll-badge [tone]="res.status === 'Completed' ? 'success' : 'warning'" [dot]="true">{{ res.status }}</ll-badge>
              <ll-badge tone="neutral">Tokens: {{ res.totalTokensUsed }} / {{ res.budgetLimitTokens }}</ll-badge>
              <span class="font-mono text-[11px] text-[var(--color-text-muted)]">trace: {{ res.traceId }}</span>
            </div>

            }
            @if (res.partialFailureNotice) {
              <ll-alert tone="warning" [message]="res.partialFailureNotice" />
            }

            <!-- Cited Lesson Sources -->
            @if (res.citedSources.length > 0) {
              <div class="space-y-1.5">
                <div class="text-[11px] font-bold uppercase text-[var(--color-text-secondary)]">
                  {{ 'm4.ragCitedSources' | t }} ({{ res.citedSources.length }})
                </div>
                <div class="flex flex-wrap gap-1.5">
                  @for (src of res.citedSources; track src.chunkId) {
                    <a
                      [routerLink]="['/app/lessons', src.lessonId]"
                      class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-primary)]/30 bg-[var(--color-primary-soft)]/40 px-2.5 py-1 text-xs font-semibold text-[var(--color-primary)] hover:underline"
                    >
                      <ll-icon name="book-open" [size]="12" />
                      <span>{{ src.title }}
                        @if (res.status === 'SearchOnly') { <span class="block text-xs font-normal">{{ src.excerpt }}</span> }
                      </span>
                      <span class="text-[10px] opacity-75">({{ src.levelCode }})</span>
                    </a>
                  }
                </div>
              </div>
            }

            @if (res.status === 'SearchOnly' && !res.citedSources.length) { <p>{{ 'm4.noMatchingLessons' | t }}</p> }
            @if (res.explanationReply) {
            <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3.5 space-y-1.5 text-xs sm:text-sm">
              <p class="font-semibold text-[var(--color-text-primary)]">{{ res.explanationReply }}</p>
              @if (res.detailedExplanation) {
                <p class="text-xs text-[var(--color-text-secondary)]">{{ res.detailedExplanation }}</p>
              }
            </div>

            }
            @if (res.generatedExercisesJob; as gen) {
              <div class="rounded-xl border border-[var(--color-success)]/30 bg-[var(--color-success-soft)]/30 p-3 flex flex-wrap items-center justify-between gap-2 text-xs">
                <span class="font-bold text-[var(--color-text-primary)]">
                  {{ 'm4.ragStep2Ready' | t }}: {{ gen.exercises.length }} {{ 'practice.exercisesUnit' | t }}
                </span>
                <a routerLink="/app/ai/generator" class="font-bold text-[var(--color-primary)] hover:underline">
                  {{ 'nav.aiGenerator' | t }} →
                </a>
              </div>
            }
          </div>
        }
      </div>
    </ll-card>
  `,
})
export class AiRagWorkflowPanelComponent {
  private readonly registry = inject(LanguageRegistryStore);
  protected readonly level = computed(() => this.registry.data()?.defaultAiLevel);
  private readonly session = inject(SessionStore);
  protected readonly searchOnly = computed(() => !this.session.hasEntitlement(ENTITLEMENT_KEYS.aiTutor)
    || !this.session.hasEntitlement(ENTITLEMENT_KEYS.aiExerciseGenerator));
  private readonly knowledgeApi = inject(KnowledgeApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly topicQuery = signal('');
  protected readonly running = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly context = computed(() => ({
    targetLanguage: this.session.learningContext()?.language ?? this.registry.defaultLanguage()?.code,
    instructionLocale: this.i18n.locale(),
    levelCode: this.level(),
    searchOnly: this.searchOnly(),
  }));
  protected readonly result = linkedSignal<ExplainAndPracticeWorkflowResponse | null>(() => {
    this.context();
    return null;
  });

  protected async runWorkflow(): Promise<void> {
    const context = this.context();
    const { levelCode, targetLanguage, instructionLocale } = context;
    if (!levelCode || !targetLanguage || this.topicQuery().trim().length < 3) return;
    this.running.set(true);
    this.error.set(null);
    this.result.set(null);
    try {
      const res = await firstValueFrom(
        this.knowledgeApi.runExplainAndPractice({
          topicQuery: this.topicQuery().trim(),
          targetLanguage,
          instructionLocale,
          levelCode,
          exerciseCount: 3,
        }),
      );
      if (context === this.context()) this.result.set(res);
    } catch (err: unknown) {
      this.error.set(extractApiError(err, 'Workflow error'));
    } finally {
      this.running.set(false);
    }
  }
}
