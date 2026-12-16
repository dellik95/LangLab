import { SessionStore } from '../../core/session/session.store';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../../core/ai/ai-api.service';
import {
  AiQuotaSummaryDto,
  RelatedExpressionDto,
  TranslationHistoryItemDto,
  TranslationLangCode,
  TranslationResultDto,
} from '../../core/ai/ai.models';
import { ApiErrorKind, isApiError } from '../../core/api/api-error.model';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import {
  UiAlert,
  UiIcon,
  UiPageHeader,
  UiTabItem,
  UiTabs,
} from '../../shared/ui';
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
  private readonly aiApi = inject(AiApiService);
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly route = inject(ActivatedRoute, { optional: true });

  protected readonly activeTab = signal<string>('translator');
  protected readonly sourceLanguage = signal<TranslationLangCode>(this.i18n.locale());
  protected readonly targetLanguage = signal<TranslationLangCode>(this.session.user()?.activeTargetLanguage ?? '');
  protected readonly sourceText = signal('');

  protected readonly result = signal<TranslationResultDto | null>(null);
  protected readonly translating = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly errorTraceId = signal<string | null>(null);
  protected readonly retryAfterSeconds = signal<number | null>(null);
  protected readonly infoBanner = signal<string | null>(null);

  protected readonly quota = signal<AiQuotaSummaryDto | null>(null);
  protected readonly history = signal<readonly TranslationHistoryItemDto[]>([]);
  protected readonly historyLoading = signal(false);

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

  protected readonly compactRemainingTokens = computed(() => {
    const tokens = this.quota()?.remainingTokens ?? 0;
    return tokens >= 1000 ? `${(tokens / 1000).toFixed(1)}k` : String(tokens);
  });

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
    void this.loadHistory();
  }

  protected onSwapLanguages(): void {
    const prevSource = this.sourceLanguage();
    const prevTarget = this.targetLanguage();
    this.sourceLanguage.set(prevTarget);
    this.targetLanguage.set(prevSource);

    const res = this.result();
    if (res && !this.isResultStale()) {
      this.sourceText.set(res.translation);
    }
  }

  protected applySample(sample: { src: TranslationLangCode; tgt: TranslationLangCode; text: string }): void {
    this.sourceLanguage.set(sample.src);
    this.targetLanguage.set(sample.tgt);
    this.sourceText.set(sample.text);
    this.errorMessage.set(null);
    this.retryAfterSeconds.set(null);
  }

  protected async onTranslate(): Promise<void> {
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

    const requestId = this.createRequestId();

    try {
      // CEFR level is resolved automatically on the server from the learner's active language profile
      const response = await firstValueFrom(
        this.aiApi.translate({
          sourceLanguage: this.sourceLanguage(),
          targetLanguage: this.targetLanguage(),
          text,
          instructionLocale: this.i18n.locale(),
          requestId,
        }),
      );

      this.result.set(response);
      void this.loadQuota();
      void this.loadHistory();
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorTraceId.set(error.traceId);
        if (error.kind === ApiErrorKind.RateLimited) {
          this.retryAfterSeconds.set(error.retryAfterSeconds ?? 60);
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
      this.translating.set(false);
    }
  }

  protected async onSaveMainPhrase(): Promise<void> {
    const res = this.result();
    if (!res || this.savingWord() || this.savedMainPhrase()) return;

    const spanishText = res.targetLanguage === 'es' ? res.translation : res.sourceText;
    const translatedGloss = res.targetLanguage === 'es' ? res.sourceText : res.translation;

    this.savingWord.set(true);
    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          targetLanguage: 'es',
          lemma: spanishText.slice(0, 120),
          translation: translatedGloss.slice(0, 200),
          example: res.examples[0] ?? spanishText.slice(0, 240),
          topic: 'AI Translator',
          levelCode: res.levelCode,
          partOfSpeech: 'phrase',
          sourceType: 'AiTranslator',
          sourceId: res.entryId,
        }),
      );
      this.savedMainPhrase.set(true);
      this.infoBanner.set(this.i18n.translate('ai.savedToVocabNotice'));
    } catch {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    } finally {
      this.savingWord.set(false);
    }
  }

  protected async onSaveExpression(expr: RelatedExpressionDto): Promise<void> {
    const res = this.result();
    if (!res || this.savedExpressions().has(expr.expression)) return;

    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          targetLanguage: 'es',
          lemma: expr.expression.slice(0, 120),
          translation: expr.translation.slice(0, 200),
          example: res.targetLanguage === 'es' ? res.translation : res.sourceText,
          topic: 'AI Translator',
          levelCode: res.levelCode,
          partOfSpeech: 'phrase',
          sourceType: 'AiTranslator',
          sourceId: res.entryId,
        }),
      );
      const next = new Set(this.savedExpressions());
      next.add(expr.expression);
      this.savedExpressions.set(next);
      this.infoBanner.set(this.i18n.translate('ai.savedToVocabNotice'));
    } catch {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    }
  }

  protected async onSubmitReport(reason: string): Promise<void> {
    const res = this.result();
    if (!res || this.reporting()) return;

    this.reporting.set(true);
    try {
      await firstValueFrom(
        this.aiApi.submitReport({
          agentKey: 'translator',
          traceId: res.traceId,
          reason,
          snippet: `${res.sourceText} -> ${res.translation}`.slice(0, 400),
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
      this.history.update((items) => items.filter((item) => item.id !== entryId));
    } catch {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    }
  }

  private async loadQuota(): Promise<void> {
    try {
      const q = await firstValueFrom(this.aiApi.getQuota('translator'));
      this.quota.set(q);
    } catch {
      // Non-blocking quota pill
    }
  }

  private async loadHistory(): Promise<void> {
    this.historyLoading.set(true);
    try {
      const items = await firstValueFrom(this.aiApi.getHistory(20));
      this.history.set(items);
    } catch {
      // Non-blocking history list
    } finally {
      this.historyLoading.set(false);
    }
  }

  private createRequestId(): string {
    if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
      return `tr-${crypto.randomUUID()}`;
    }
    return `tr-${Math.random().toString(36).slice(2)}-${Math.random().toString(36).slice(2)}`;
  }
}
