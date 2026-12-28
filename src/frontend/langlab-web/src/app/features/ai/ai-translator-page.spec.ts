import { AiUsageApi } from '../../core/ai/ai-usage-api.service';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { TranslationApi } from '../../core/ai/translation-api.service';
import { AiQuotaSummaryDto, TranslationResultDto } from '../../core/ai/ai.models';
import { ApiError, ApiErrorKind } from '../../core/api/api-error.model';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import { SessionStore } from '../../core/session/session.store';
import { AiTranslatorPage } from './ai-translator-page';

describe('AiTranslatorPage', () => {
  const sampleQuota: AiQuotaSummaryDto = {
    agentKey: 'translator',
    periodKey: '2026-12',
    monthlyTokenLimit: 100000,
    usedTokens: 1200,
    reservedTokens: 0,
    remainingTokens: 98800,
    monthlySpendCapUsd: 5.0,
    spentUsd: 0.001,
    provider: 'AzureOpenAI',
    region: 'swedencentral',
    euDataResidencyEnforced: true,
  };

  const sampleResult: TranslationResultDto = {
    entryId: 'entry-1',
    requestId: 'req-1',
    provider: 'AzureOpenAI',
    sourceLanguage: 'uk',
    targetLanguage: 'es',
    instructionLocale: 'uk',
    levelCode: 'A1',
    sourceText: 'Привіт, як справи?',
    translation: '¡Hola! ¿Cómo estás?',
    explanation: 'Неформальне вітання іспанською.',
    grammarBreakdown: [
      { term: '¡Hola!', meaning: 'Привіт', grammarNote: 'З перевернутим знаком оклику' },
    ],
    relatedExpressions: [
      { expression: '¿Qué tal?', translation: 'Як справи?', usageHint: 'Розмовний варіант' },
    ],
    usageNote: 'Використовуйте для друзів і колег.',
    examples: ['¡Hola! ¿Cómo estás hoy? — Привіт! Як справи сьогодні?'],
    promptVersion: 'translator-v1',
    model: 'gpt-4.1-nano',
    traceId: 'trace-123',
    fromIdempotentCache: false,
    createdAtUtc: '2026-12-01T18:00:00Z',
  };

  it.each([
    { sourceLanguage: 'es', targetLanguage: 'en', sourceText: 'ciudad', translation: 'city' },
    { sourceLanguage: 'en', targetLanguage: 'es', sourceText: 'city', translation: 'ciudad' },
  ])('saves the gloss locale for $sourceLanguage → $targetLanguage independently of explanations', async pair => {
    const saveWord = vi.fn(() => of({}));
    TestBed.configureTestingModule({
      imports: [AiTranslatorPage],
      providers: [
        provideRouter([]),
        { provide: SessionStore, useValue: {
          learningContext: () => ({ language: 'es' }), sessionGeneration: () => 1,
          user: () => ({ activeTargetLanguage: 'es' }), isAuthenticated: () => true, hasEntitlement: () => true,
        } },
        { provide: TranslationApi, useValue: { getHistory: () => of([]) } },
        { provide: AiUsageApi, useValue: { getQuota: () => of(sampleQuota) } },
        { provide: VocabularyApiService, useValue: { saveWord } },
      ],
    });
    const fixture = TestBed.createComponent(AiTranslatorPage);
    fixture.detectChanges();
    const page = fixture.componentInstance;
    page['result'].set({ ...sampleResult, ...pair, instructionLocale: 'uk' });
    await page['onSaveMainPhrase']();
    expect(saveWord).toHaveBeenCalledWith(
      expect.objectContaining({ targetLanguage: 'es', lemma: 'ciudad', translation: 'city' }), 'en',
    );
    await page['onSaveExpression']({ expression: 'la ciudad', translation: 'місто', usageHint: null });
    expect(saveWord).toHaveBeenLastCalledWith(expect.objectContaining({ translation: 'місто' }), 'uk');
  });

  it('translates phrase, renders lang attribute & explanation, swaps languages, and blocks empty calls', async () => {
    let translateCalls = 0;
    let operation = '';
    const aiStub = {
      getQuota: () => of(sampleQuota),
      getHistory: () => of([]),
      translate: (request: { operation: string }) => {
        operation = request.operation;
        translateCalls++;
        return of(sampleResult);
      },
      submitReport: () => of({ id: 'r1', agentKey: 'translator', traceId: 'trace-123', reason: 'test', status: 'Open', createdAtUtc: '2026-12-01T18:00:00Z' }),
    };
    const vocabStub = { saveWord: () => of({}) };

    TestBed.configureTestingModule({
      imports: [AiTranslatorPage],
      providers: [
        provideRouter([]),
        { provide: TranslationApi, useValue: aiStub }, { provide: AiUsageApi, useValue: aiStub },
        { provide: VocabularyApiService, useValue: vocabStub },
      ],
    });

    const fixture = TestBed.createComponent(AiTranslatorPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    // Empty input does not trigger translate
    const translateBtn = fixture.nativeElement.querySelector('ll-button button') as HTMLButtonElement;
    expect(translateBtn.disabled).toBe(true);
    expect(translateCalls).toBe(0);

    // Enter text and submit
    const textarea = fixture.nativeElement.querySelector('textarea') as HTMLTextAreaElement;
    textarea.value = 'Привіт, як справи?';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    translateBtn.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(translateCalls).toBe(1);
    expect(operation).toBe('plain');
    const outputEl = fixture.nativeElement.querySelector('p[lang="es"]') as HTMLElement | null;
    expect(outputEl?.textContent).toContain('¡Hola! ¿Cómo estás?');
    expect(fixture.nativeElement.textContent as string).toContain('Неформальне вітання іспанською.');
  });

  it('preserves user input text and displays retry hint on 429 TooManyRequests', async () => {
    const rateLimitError: ApiError = {
      kind: ApiErrorKind.RateLimited,
      status: 429,
      title: 'Too Many Requests',
      detail: 'Quota exceeded',
      code: 'ai.quota_exceeded',
      traceId: 'trace-429',
      fieldErrors: {},
      retryAfterSeconds: 45,
    };

    const aiStub = {
      getQuota: () => of(sampleQuota),
      getHistory: () => of([]),
      translate: () => throwError(() => rateLimitError),
    };

    TestBed.configureTestingModule({
      imports: [AiTranslatorPage],
      providers: [
        provideRouter([]),
        { provide: TranslationApi, useValue: aiStub }, { provide: AiUsageApi, useValue: aiStub },
        { provide: VocabularyApiService, useValue: {} },
      ],
    });

    const fixture = TestBed.createComponent(AiTranslatorPage);
    fixture.detectChanges();

    const textarea = fixture.nativeElement.querySelector('textarea') as HTMLTextAreaElement;
    textarea.value = 'Збережений текст';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const translateBtn = fixture.nativeElement.querySelector('ll-button button') as HTMLButtonElement;
    translateBtn.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(textarea.value).toBe('Збережений текст');
    expect(fixture.nativeElement.textContent as string).toContain('45');
  });

  it('discards stale in-flight translation responses when the learner edits text and renders fallback/partial badges', async () => {
    const pending = new (await import('rxjs')).Subject<TranslationResultDto>();
    const quotaWithChars: AiQuotaSummaryDto = {
      ...sampleQuota,
      monthlyTranslationCharacterLimit: 50000,
      usedTranslationCharacters: 2500,
      remainingTranslationCharacters: 47500,
      translationResetsAtUtc: '2027-01-01T00:00:00Z',
    };
    const aiStub = {
      getQuota: () => of(quotaWithChars),
      getHistory: () => of([]),
      translate: () => pending.asObservable(),
    };

    TestBed.configureTestingModule({
      imports: [AiTranslatorPage],
      providers: [
        provideRouter([]),
        { provide: TranslationApi, useValue: aiStub },
        { provide: AiUsageApi, useValue: aiStub },
        { provide: VocabularyApiService, useValue: {} },
      ],
    });

    const fixture = TestBed.createComponent(AiTranslatorPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('47.5k');

    const textarea = fixture.nativeElement.querySelector('textarea') as HTMLTextAreaElement;
    textarea.value = 'Перший запит';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const translateBtn = fixture.nativeElement.querySelector('ll-button button') as HTMLButtonElement;
    translateBtn.click();
    fixture.detectChanges();

    // User changes input while the first request is still in flight
    textarea.value = 'Новий текст';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    pending.next(sampleResult);
    pending.complete();
    await fixture.whenStable();
    fixture.detectChanges();

    // Stale response must NOT be published
    expect(fixture.componentInstance['result']()).toBeNull();

    // Setting a degraded/fallback result displays status badges cleanly
    fixture.componentInstance['result'].set({
      ...sampleResult,
      isFallback: true,
      qualityStatus: 'uncertain',
      explanationUnavailableReason: 'ai.provider_unavailable',
    });
    fixture.detectChanges();
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Резервний маршрут');
    expect(text).toContain('Потребує перевірки');
    expect(text).toContain('AI-пояснення тимчасово недоступне');
  });

  it('hides the AI Explain button when AI runtime is unavailable even if the user has the entitlement', async () => {
    const unavailableQuota: AiQuotaSummaryDto = {
      ...sampleQuota,
      isAvailable: false,
    };
    const aiStub = {
      getQuota: () => of(unavailableQuota),
      getHistory: () => of([]),
      translate: () => of(sampleResult),
    };

    TestBed.configureTestingModule({
      imports: [AiTranslatorPage],
      providers: [
        provideRouter([]),
        {
          provide: SessionStore,
          useValue: {
            learningContext: () => ({ language: 'es' }),
            sessionGeneration: () => 1,
            user: () => ({ activeTargetLanguage: 'es' }),
            isAuthenticated: () => true,
            hasEntitlement: () => true,
          },
        },
        { provide: TranslationApi, useValue: aiStub },
        { provide: AiUsageApi, useValue: aiStub },
        { provide: VocabularyApiService, useValue: {} },
      ],
    });

    const fixture = TestBed.createComponent(AiTranslatorPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).not.toContain('Перекласти й пояснити з AI');
  });
});
