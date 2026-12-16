import { SessionStore } from '../../../core/session/session.store';
import { LanguageRegistryStore, optionSelection } from '../../../core/languages/language-registry.store';
import { Component, computed, inject, linkedSignal, OnInit, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../../../core/ai/ai-api.service';
import {
  AiQuotaSummaryDto,
  ExerciseSetDetailDto,
  ExerciseSetSummaryDto,
} from '../../../core/ai/ai.models';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiIcon,
  UiPageHeader,
  UiStateBox,
} from '../../../shared/ui';
import { AiToolsNav } from '../components/ai-tools-nav';

@Component({
  selector: 'll-ai-exercise-generator-page',
  imports: [
    AiToolsNav,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiIcon,
    UiPageHeader,
    UiStateBox,
  ],
  templateUrl: './ai-exercise-generator-page.html',
})
export class AiExerciseGeneratorPage implements OnInit {
  protected readonly languageStore = inject(LanguageRegistryStore);
  private readonly sessionStore = inject(SessionStore);
  private readonly aiApi = inject(AiApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );
  private readonly router = inject(Router);

  protected readonly levels = this.languageStore.levels;
  protected readonly exerciseTypes = this.languageStore.exerciseTypes;
  protected readonly counts = this.languageStore.exerciseCounts;

  protected readonly topic = signal('');
  protected readonly selectedLevel = this.languageStore.levelSelection(true);
  protected readonly selectedType = optionSelection(this.exerciseTypes);
  protected readonly selectedCount = linkedSignal({
    source: this.languageStore.data,
    computation: (options, previous): number => {
      const current = previous?.value;
      return typeof current === 'number' && options && current >= options.exerciseMinCount && current <= options.exerciseMaxCount
        ? current : options?.defaultExerciseCount ?? 0;
    },
  });

  protected readonly generating = signal(false);
  protected readonly startingSession = signal(false);
  protected readonly submittingReview = signal(false);
  protected readonly loadingHistory = signal(false);

  protected readonly currentSet = signal<ExerciseSetDetailDto | null>(null);
  protected readonly recentSets = signal<readonly ExerciseSetSummaryDto[]>([]);
  protected readonly quota = signal<AiQuotaSummaryDto | null>(null);

  protected readonly errorMessage = signal<string | null>(null);
  protected readonly errorTraceId = signal<string | null>(null);
  protected readonly infoBanner = signal<string | null>(null);

  protected readonly sampleTopics = computed(() =>
    this.i18n.locale() === 'en'
      ? ['Ser vs Estar', 'Ordering at a Café', 'Daily Routine & Reflexive Verbs', 'Travel & Directions', 'Pretérito Indefinido']
      : ['Ser vs Estar', 'У кав’ярні та ресторані', 'Щоденна рутина (зворотні дієслова)', 'Подорожі та транспорт', 'Минулий час Pretérito Indefinido'],
  );

  protected readonly compactRemainingTokens = computed(() => {
    const tokens = this.quota()?.remainingTokens ?? 0;
    return tokens >= 1000 ? `${(tokens / 1000).toFixed(1)}k` : String(tokens);
  });

  ngOnInit(): void {
    void this.loadInitial();
  }

  protected onTopicInput(event: Event): void {
    this.topic.set((event.target as HTMLInputElement).value);
  }

  protected readonly canGenerate = computed(() => !!this.languageStore.data() && !!this.language() &&
    !!this.selectedLevel() && !this.generating());

  protected async onGenerate(): Promise<void> {
    if (!this.canGenerate()) {
      return;
    }

    const trimmedTopic = this.topic().trim();
    if (!trimmedTopic) {
      this.errorMessage.set(this.i18n.translate('ai.genTopicRequired'));
      return;
    }

    this.errorMessage.set(null);
    this.errorTraceId.set(null);
    this.infoBanner.set(null);
    this.generating.set(true);

    try {
      const result = await firstValueFrom(
        this.aiApi.generateExerciseSet({
          topic: trimmedTopic,
          targetLanguage: this.language(),
          instructionLocale: this.i18n.locale(),
          levelCode: this.selectedLevel(),
          exerciseType: this.selectedType(),
          count: this.selectedCount(),
          requestId: this.createIdempotencyKey('gen'),
        }),
      );
      this.currentSet.set(result);
      this.recentSets.update((list) => [result.job, ...list.filter((j) => j.id !== result.job.id)]);
      void this.loadQuota();
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.generating.set(false);
    }
  }

  protected async onSelectRecentSet(summary: ExerciseSetSummaryDto): Promise<void> {
    this.errorMessage.set(null);
    try {
      const detail = await firstValueFrom(this.aiApi.getExerciseSet(summary.id));
      this.currentSet.set(detail);
    } catch (err: unknown) {
      this.applyError(err);
    }
  }

  protected async onStartPrivateSession(): Promise<void> {
    const active = this.currentSet();
    if (!active || this.startingSession()) {
      return;
    }

    this.errorMessage.set(null);
    this.startingSession.set(true);
    try {
      const startKey = `start-${active.job.id}`;
      const response = await firstValueFrom(this.aiApi.startExerciseSetSession(active.job.id, startKey));
      await this.router.navigate(['/app/practice/session', response.sessionId]);
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.startingSession.set(false);
    }
  }

  protected async onSubmitForEditorialReview(): Promise<void> {
    const active = this.currentSet();
    if (!active || this.submittingReview()) {
      return;
    }

    this.errorMessage.set(null);
    this.submittingReview.set(true);
    try {
      const updated = await firstValueFrom(this.aiApi.submitExerciseSetForReview(active.job.id));
      this.currentSet.set(updated);
      this.infoBanner.set(this.i18n.translate('ai.genSubmittedReview'));
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.submittingReview.set(false);
    }
  }

  protected extractPreviewText(payload: Readonly<Record<string, unknown>>): string | null {
    const sentence = payload['sentence'];
    if (typeof sentence === 'string' && sentence.trim()) {
      return sentence;
    }
    const statement = payload['statement'];
    if (typeof statement === 'string' && statement.trim()) {
      return statement;
    }
    const sourceText = payload['sourceText'];
    if (typeof sourceText === 'string' && sourceText.trim()) {
      return sourceText;
    }
    return null;
  }

  protected extractPreviewOptions(payload: Readonly<Record<string, unknown>>): readonly string[] {
    const options = payload['options'];
    if (Array.isArray(options)) {
      return options.filter((o): o is string => typeof o === 'string');
    }
    const tokens = payload['tokens'];
    if (Array.isArray(tokens)) {
      return tokens.filter((t): t is string => typeof t === 'string');
    }
    return [];
  }

  private async loadInitial(): Promise<void> {
    this.loadingHistory.set(true);
    try {
      const [sets] = await Promise.all([
        firstValueFrom(this.aiApi.listExerciseSets(15)),
        this.loadQuota(),
      ]);
      this.recentSets.set(sets);
    } catch {
      // Non-critical initial history load
    } finally {
      this.loadingHistory.set(false);
    }
  }

  private async loadQuota(): Promise<void> {
    try {
      const q = await firstValueFrom(this.aiApi.getQuota('exercise-generator'));
      this.quota.set(q);
    } catch {
      // Non-critical
    }
  }

  private applyError(err: unknown): void {
    if (isApiError(err)) {
      this.errorMessage.set(err.detail || this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(err.traceId);
    } else {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(null);
    }
  }

  private createIdempotencyKey(prefix: string): string {
    const rand =
      typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
        ? crypto.randomUUID()
        : `${Date.now()}-${Math.random().toString(36).slice(2, 10)}`;
    return `${prefix}-${rand}`;
  }
}
