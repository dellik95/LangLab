import { newActionId } from '../../../core/api/action-id';
import { rxResource } from '@angular/core/rxjs-interop';
import { AiQuota } from '../components/ai-quota';
import { AiUnavailableBanner } from '../components/ai-unavailable-banner';
import { isAiAgentUnavailable } from '../../../core/ai/ai-quota.helpers';
import { AiUsageApi } from '../../../core/ai/ai-usage-api.service';
import { SessionStore } from '../../../core/session/session.store';
import { LanguageRegistryStore, optionSelection } from '../../../core/languages/language-registry.store';
import { Component, computed, inject, linkedSignal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ExerciseGeneratorApi } from '../../../core/ai/exercise-api.service';
import {
  ExerciseSetDetailDto,
  ExerciseSetSummaryDto,
} from '../../../core/ai/ai.models';
import { aiErrors } from '../ai-error';
import { aiContext, aiHistory } from '../ai-tool';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiIcon, UiPageHeader, UiStateBox } from '../../../shared/ui';
import { AiToolsNav } from '../components/ai-tools-nav';

@Component({
  selector: 'll-ai-exercise-generator-page',
  imports: [
    AiQuota,
    AiUnavailableBanner,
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
export class AiExerciseGeneratorPage {
  protected readonly languageStore = inject(LanguageRegistryStore);
  private readonly sessionStore = inject(SessionStore);
  private readonly usage = inject(AiUsageApi);
  private readonly aiApi = inject(ExerciseGeneratorApi);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );
  private readonly context = aiContext(this.language);
  private readonly router = inject(Router);

  protected readonly levels = this.languageStore.levels;
  protected readonly exerciseTypes = this.languageStore.exerciseTypes;
  protected readonly counts = this.languageStore.exerciseCounts;

  protected readonly topic = this.context.local('');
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

  protected readonly generating = this.context.local(false);
  protected readonly startingSession = this.context.local(false);
  protected readonly submittingReview = this.context.local(false);

  protected readonly currentSet = this.context.local<ExerciseSetDetailDto | null>(null);
  private readonly history = aiHistory(this.context, () => this.aiApi.listExerciseSets(15));
  protected readonly loadingHistory = this.history.loading;
  protected readonly recentSets = this.history.items;
  private readonly quotaSource = rxResource({
    params: this.context.key,
    stream: () => this.usage.getQuota('exercise-generator'),
  });
  protected readonly quota = computed(() => this.quotaSource.hasValue() ? this.quotaSource.value() : null);
  protected readonly aiUnavailable = computed(() => isAiAgentUnavailable(this.quota()));

  protected readonly errors = aiErrors(this.context.key, () => this.history.error());
  protected readonly infoBanner = this.context.local<string | null>(null);

  protected readonly sampleTopics = computed(() =>
    this.i18n.locale() === 'en'
      ? ['Ser vs Estar', 'Ordering at a Café', 'Daily Routine & Reflexive Verbs', 'Travel & Directions', 'Pretérito Indefinido']
      : ['Ser vs Estar', 'У кав’ярні та ресторані', 'Щоденна рутина (зворотні дієслова)', 'Подорожі та транспорт', 'Минулий час Pretérito Indefinido'],
  );



  protected onTopicInput(event: Event): void {
    this.topic.set((event.target as HTMLInputElement).value);
  }

  private readonly busy = computed(() => this.generating() || this.submittingReview() || this.startingSession());
  protected readonly canGenerate = computed(() => !!this.languageStore.data() && !!this.language() &&
    !!this.selectedLevel() && !this.busy() && !this.aiUnavailable());

  protected async onGenerate(): Promise<void> {
    if (!this.canGenerate()) {
      return;
    }

    const trimmedTopic = this.topic().trim();
    if (!trimmedTopic) {
      this.errors.validation('ai.genTopicRequired');
      return;
    }

    this.errors.clear();
    this.infoBanner.set(null);
    this.generating.set(true);

    const valid = this.context.begin();
    try {
      const result = await firstValueFrom(
        this.aiApi.generateExerciseSet({
          topic: trimmedTopic,
          targetLanguage: this.language(),
          instructionLocale: this.i18n.locale(),
          levelCode: this.selectedLevel(),
          exerciseType: this.selectedType(),
          count: this.selectedCount(),
          requestId: newActionId(),
        }),
      );
      if (!valid()) return;
      this.currentSet.set(result);
      this.history.reload();
      this.quotaSource.reload();
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.generating.set(false);
    }
  }

  protected async onSelectRecentSet(summary: ExerciseSetSummaryDto): Promise<void> {
    if (this.busy()) return;
    this.errors.clear();
    const valid = this.context.begin();
    try {
      const detail = await firstValueFrom(this.aiApi.getExerciseSet(summary.id));
      if (!valid()) return;
      this.currentSet.set(detail);
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    }
  }

  protected async onStartPrivateSession(): Promise<void> {
    const active = this.currentSet();
    if (!active || this.busy()) {
      return;
    }

    this.errors.clear();
    this.startingSession.set(true);
    const valid = this.context.begin();
    try {
      const startKey = `start-${active.job.id}`;
      const response = await firstValueFrom(this.aiApi.startExerciseSetSession(active.job.id, startKey));
      if (!valid()) return;
      await this.router.navigate(['/app/practice/session', response.sessionId]);
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.startingSession.set(false);
    }
  }

  protected async onSubmitForEditorialReview(): Promise<void> {
    const active = this.currentSet();
    if (!active || this.busy()) {
      return;
    }

    this.errors.clear();
    this.submittingReview.set(true);
    const valid = this.context.begin();
    try {
      const updated = await firstValueFrom(this.aiApi.submitExerciseSetForReview(active.job.id));
      if (!valid()) return;
      this.currentSet.set(updated);
      this.infoBanner.set(this.i18n.translate('ai.genSubmittedReview'));
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.submittingReview.set(false);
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
}
