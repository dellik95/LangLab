import { newActionId } from '../../core/api/action-id';
import { aiContext } from './ai-tool';
import { AiUsageApi } from '../../core/ai/ai-usage-api.service';
import { rxResource } from '@angular/core/rxjs-interop';
import { ENTITLEMENT_KEYS, SessionStore } from '../../core/session/session.store';
import { Component, computed, inject, linkedSignal, OnInit, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslationApi } from '../../core/ai/translation-api.service';
import {
  AiQuotaSummaryDto,
  RelatedExpressionDto,
  TranslationHistoryItemDto,
  TranslationLangCode,
  TranslationResultDto,
} from '../../core/ai/ai.models';
import {
  AI_AGENT_KEYS,
  AI_UI_LIMITS,
  formatCompactCount,
  isAiAgentAvailable,
  isTokenQuotaExhausted,
  isTranslationQuotaExhausted,
  TRANSLATION_OPERATIONS,
  type TranslationOperation,
  VOCAB_TRANSLATOR_DEFAULTS,
} from '../../core/ai/ai-quota.helpers';
import { ApiErrorKind, isApiError } from '../../core/api/api-error.model';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import { UiAlert, UiIcon, UiPageHeader, UiTabItem, UiTabs } from '../../shared/ui';
import { AiToolsNav } from './components/ai-tools-nav';
import { TranslatorHistoryList } from './components/translator-history-list';
import { TranslatorInsightsPanel } from './components/translator-insights-panel';
import { TranslatorWorkspaceCard } from './components/translator-workspace-card';

@Component({
  selector: 'll-ai-translator-page',
  imports: [
    AiToolsNav,
    TranslatePipe,
    TranslatorHistoryList,
    TranslatorInsightsPanel,
    TranslatorWorkspaceCard,
    UiAlert,
    UiIcon,
    UiPageHeader,
    UiTabs,
  ],
  templateUrl: './ai-translator-page.html',
})
export class AiTranslatorPage implements OnInit {
  private readonly session = inject(SessionStore);
  private readonly usage = inject(AiUsageApi);
  private readonly aiApi = inject(TranslationApi);
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly route = inject(ActivatedRoute, { optional: true });

  private readonly learningLanguage = computed(() => this.session.learningContext()?.language ?? '');
  private readonly context = aiContext(this.learningLanguage);
  protected readonly activeTab = signal<string>('translator');
  protected readonly sourceLanguage = linkedSignal<TranslationLangCode>(() => this.context.key().locale);
  protected readonly targetLanguage = linkedSignal<TranslationLangCode>(() => this.context.key().language);
  protected readonly sourceText = this.context.local('');
  private readonly pair = computed(() => ({
    from: this.sourceLanguage(), to: this.targetLanguage(), scope: this.context.key(),
  }));
  private readonly query = computed(() => ({ pair: this.pair(), text: this.sourceText().trim() }));

  protected readonly result = linkedSignal({ source: this.pair, computation: (): TranslationResultDto | null => null });
  protected readonly translating = linkedSignal({ source: this.query, computation: (): boolean => false });
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly errorTraceId = signal<string | null>(null);
  protected readonly retryAfterSeconds = signal<number | null>(null);
  protected readonly infoBanner = signal<string | null>(null);

  protected readonly quota = signal<AiQuotaSummaryDto | null>(null);
  protected readonly translationQuotaExhausted = computed(() => isTranslationQuotaExhausted(this.quota()));
  protected readonly tokenQuotaExhausted = computed(() => isTokenQuotaExhausted(this.quota()));
  protected readonly canExplain = computed(
    () =>
      this.session.hasEntitlement(ENTITLEMENT_KEYS.aiTranslator) &&
      isAiAgentAvailable(this.quota()) &&
      !this.tokenQuotaExhausted(),
  );
  private readonly historyResource = rxResource({
    params: () => this.activeTab() === 'history' ? this.session.sessionGeneration() : undefined,
    stream: () => this.aiApi.getHistory(AI_UI_LIMITS.historyDefaultLimit),
  });
  protected readonly history = computed(() => this.historyResource.hasValue() ? this.historyResource.value() : []);
  protected readonly historyLoading = this.historyResource.isLoading;

  protected readonly savingWord = signal(false);
  protected readonly savedMainPhrase = signal(false);
  protected readonly savedExpressions = signal<ReadonlySet<string>>(new Set());
  protected readonly reporting = signal(false);
  protected readonly reportSubmitted = signal(false);

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'translator', iconName: 'sparkles', label: this.i18n.translate('ai.tabTranslator') },
    {
      id: 'history',
      iconName: 'clock',
      label: this.i18n.translate('ai.tabHistory'),
      badge: this.history().length > 0 ? this.history().length : null,
    },
  ]);

  protected readonly isResultStale = computed(() => {
    const res = this.result();
    if (!res) return false;
    return (
      res.sourceText.trim() !== this.sourceText().trim() ||
      res.sourceLanguage !== this.sourceLanguage() ||
      res.targetLanguage !== this.targetLanguage()
    );
  });

  protected readonly compactRemainingTokens = computed(() =>
    formatCompactCount(this.quota()?.remainingTokens ?? 0),
  );

  protected readonly compactRemainingChars = computed(() => {
    const chars = this.quota()?.remainingTranslationCharacters;
    if (chars === undefined || chars === null) return null;
    return formatCompactCount(chars);
  });

  protected readonly quotaResetDate = computed(() => {
    const iso = this.quota()?.translationResetsAtUtc;
    if (!iso) return null;
    try {
      return new Intl.DateTimeFormat(this.formatLocale(), { month: 'short', day: 'numeric', timeZone: 'UTC' }).format(new Date(iso));
    } catch {
      return iso.slice(0, 10);
    }
  });

  private requestSeq = 0;

  protected readonly samplePrompts = computed(() =>
    this.session.learningContext()?.language !== 'es' ? [] : this.i18n.locale() === 'en'
      ? [
          { src: 'en' as const, tgt: 'es' as const, text: 'I would like a coffee with milk, please.' },
          { src: 'es' as const, tgt: 'en' as const, text: 'Quiero reservar una habitación para dos personas del 10 al 15 de julio.' },
          { src: 'en' as const, tgt: 'es' as const, text: 'Where is the nearest pharmacy?' },
        ]
      : [
          { src: 'uk' as const, tgt: 'es' as const, text: 'Я зазвичай снідаю о 8-й годині, а потім йду на заняття.' },
          { src: 'es' as const, tgt: 'uk' as const, text: 'Quiero reservar una habitación para dos personas del 10 al 15 de julio.' },
          { src: 'uk' as const, tgt: 'es' as const, text: 'Доброго ранку! Де знаходиться вокзал?' },
        ],
  );

  ngOnInit(): void {
    const uiLang: TranslationLangCode = this.i18n.locale() === 'en' ? 'en' : 'uk';
    const params = this.route?.snapshot.queryParamMap;
    const prefillText = params?.get('text')?.trim() ?? '';
    const fromParam = params?.get('from')?.trim().toLowerCase() ?? '';
    const toParam = params?.get('to')?.trim().toLowerCase() ?? '';

    const active = this.session.user()?.activeTargetLanguage ?? this.targetLanguage();
    const isValidLang = (value: string) => {
      try { return Intl.getCanonicalLocales(value).length === 1; }
      catch { return false; }
    };

    if (prefillText) {
      this.sourceLanguage.set(isValidLang(fromParam) ? fromParam : active);
      this.targetLanguage.set(isValidLang(toParam) ? toParam : uiLang);
      this.sourceText.set(prefillText);
      void this.onTranslate();
    } else {
      this.sourceLanguage.set(uiLang);
      this.targetLanguage.set(active);
    }

    void this.loadQuota();
  }

  protected onSwapLanguages(): void {
    const translated = this.isResultStale() ? null : this.result()?.translation;
    const prevSource = this.sourceLanguage();
    const prevTarget = this.targetLanguage();
    this.sourceLanguage.set(prevTarget);
    this.targetLanguage.set(prevSource);

    if (translated) this.sourceText.set(translated);
  }

  protected applySample(sample: { src: TranslationLangCode; tgt: TranslationLangCode; text: string }): void {
    this.sourceLanguage.set(sample.src);
    this.targetLanguage.set(sample.tgt);
    this.sourceText.set(sample.text);
    this.errorMessage.set(null);
    this.retryAfterSeconds.set(null);
  }

  protected async onTranslate(operation: TranslationOperation = TRANSLATION_OPERATIONS.plain): Promise<void> {
    if (operation === TRANSLATION_OPERATIONS.explain && (!this.canExplain() || this.tokenQuotaExhausted())) return;
    if (operation === TRANSLATION_OPERATIONS.plain && this.translationQuotaExhausted()) return;
    const text = this.sourceText().trim();
    if (!text || this.translating()) {
      return;
    }

    this.translating.set(true);
    this.errorMessage.set(null);
    this.errorTraceId.set(null);
    this.retryAfterSeconds.set(null);
    this.infoBanner.set(null);
    this.savedMainPhrase.set(false);
    this.savedExpressions.set(new Set());
    this.reportSubmitted.set(false);

    const query = this.query();
    const seq = ++this.requestSeq;
    const isCurrent = this.context.begin();
    const current = () =>
      this.requestSeq === seq &&
      isCurrent() &&
      query.text === this.sourceText().trim() &&
      query.pair.from === this.sourceLanguage() &&
      query.pair.to === this.targetLanguage();
    const requestId = newActionId();

    try {
      // CEFR level is resolved automatically on the server from the learner's active language profile
      const response = await firstValueFrom(
        this.aiApi.translate({
          operation,
          sourceLanguage: this.sourceLanguage(),
          targetLanguage: this.targetLanguage(),
          text,
          instructionLocale: this.i18n.locale(),
          requestId,
        }),
      );

      if (!current()) return;
      this.result.set(response);
      void this.loadQuota();
    } catch (error: unknown) {
      if (!current()) return;
      if (isApiError(error)) {
        this.errorTraceId.set(error.traceId);
        if (error.kind === ApiErrorKind.RateLimited) {
          this.retryAfterSeconds.set(error.retryAfterSeconds ?? AI_UI_LIMITS.defaultRetryAfterSeconds);
          this.errorMessage.set(
            error.detail || this.i18n.translate('ai.rateLimitFallback'),
          );
        } else {
          this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
        }
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      if (current()) this.translating.set(false);
    }
  }

  protected async onSaveMainPhrase(): Promise<void> {
    const res = this.result();
    if (!res || this.savingWord() || this.savedMainPhrase()) return;

    const language = this.learningLanguage();
    if (!language || (language !== res.targetLanguage && language !== res.sourceLanguage)) return;
    // The chosen pair may differ from the UI locale, including when reopening history.
    const learningTarget = res.targetLanguage === language;
    const term = learningTarget ? res.translation : res.sourceText;
    const translatedGloss = learningTarget ? res.sourceText : res.translation;
    const glossLocale = learningTarget ? res.sourceLanguage : res.targetLanguage;

    this.savingWord.set(true);
    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          targetLanguage: language,
          lemma: term.slice(0, AI_UI_LIMITS.vocabLemmaMaxChars),
          translation: translatedGloss.slice(0, AI_UI_LIMITS.vocabTranslationMaxChars),
          example: res.examples[0] ?? term.slice(0, AI_UI_LIMITS.vocabExampleMaxChars),
          topic: VOCAB_TRANSLATOR_DEFAULTS.topic,
          levelCode: res.levelCode,
          partOfSpeech: VOCAB_TRANSLATOR_DEFAULTS.partOfSpeech,
          sourceType: VOCAB_TRANSLATOR_DEFAULTS.sourceType,
          sourceId: res.entryId,
        }, glossLocale),
      );
      if (this.result() !== res) return;
      this.savedMainPhrase.set(true);
      this.infoBanner.set(this.i18n.translate('ai.savedToVocabNotice'));
    } catch {
      if (this.result() === res) this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    } finally {
      this.savingWord.set(false);
    }
  }

  protected async onSaveExpression(expr: RelatedExpressionDto): Promise<void> {
    const res = this.result();
    if (!res || !this.learningLanguage() || this.savedExpressions().has(expr.expression)) return;

    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          targetLanguage: this.learningLanguage(),
          lemma: expr.expression.slice(0, AI_UI_LIMITS.vocabLemmaMaxChars),
          translation: expr.translation.slice(0, AI_UI_LIMITS.vocabTranslationMaxChars),
          example: res.targetLanguage === this.learningLanguage() ? res.translation : res.sourceText,
          topic: VOCAB_TRANSLATOR_DEFAULTS.topic,
          levelCode: res.levelCode,
          partOfSpeech: VOCAB_TRANSLATOR_DEFAULTS.partOfSpeech,
          sourceType: VOCAB_TRANSLATOR_DEFAULTS.sourceType,
          sourceId: res.entryId,
        }, res.instructionLocale),
      );
      if (this.result() !== res) return;
      const next = new Set(this.savedExpressions());
      next.add(expr.expression);
      this.savedExpressions.set(next);
      this.infoBanner.set(this.i18n.translate('ai.savedToVocabNotice'));
    } catch {
      if (this.result() === res) this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    }
  }

  protected async onSubmitReport(reason: string): Promise<void> {
    const res = this.result();
    if (!res || this.reporting()) return;

    this.reporting.set(true);
    try {
      await firstValueFrom(
        this.usage.submitReport({
          agentKey: AI_AGENT_KEYS.translator,
          traceId: res.traceId,
          reason,
          snippet: `${res.sourceText} -> ${res.translation}`.slice(0, AI_UI_LIMITS.reportSnippetMaxChars),
        }),
      );
      this.reportSubmitted.set(true);
    } catch {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    } finally {
      this.reporting.set(false);
    }
  }

  protected onLoadHistoryItem(item: TranslationHistoryItemDto): void {
    this.sourceLanguage.set(item.sourceLanguage);
    this.targetLanguage.set(item.targetLanguage);
    this.sourceText.set(item.sourceText);
    this.result.set({
      entryId: item.id,
      requestId: item.id,
      sourceLanguage: item.sourceLanguage,
      targetLanguage: item.targetLanguage,
      instructionLocale: item.instructionLocale,
      levelCode: item.levelCode,
      sourceText: item.sourceText,
      translation: item.translatedText,
      explanation: item.explanation,
      grammarBreakdown: item.grammarBreakdown,
      relatedExpressions: item.relatedExpressions,
      usageNote: item.usageNote,
      examples: item.examples,
      provider: item.provider,
      promptVersion: item.promptVersion,
      model: item.model,
      traceId: item.traceId,
      fromIdempotentCache: true,
      createdAtUtc: item.createdAtUtc,
    });
    this.savedMainPhrase.set(false);
    this.savedExpressions.set(new Set());
    this.reportSubmitted.set(false);
    this.activeTab.set('translator');
  }

  protected async onDeleteHistoryItem(entryId: string): Promise<void> {
    try {
      await firstValueFrom(this.aiApi.deleteHistoryItem(entryId));
      this.historyResource.update(items => items?.filter(item => item.id !== entryId));
    } catch {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    }
  }

  private async loadQuota(): Promise<void> {
    const current = this.context.capture();
    try {
      const q = await firstValueFrom(this.usage.getQuota(AI_AGENT_KEYS.translator));
      if (current()) this.quota.set(q);
    } catch {
      // Non-blocking quota pill
    }
  }
}
