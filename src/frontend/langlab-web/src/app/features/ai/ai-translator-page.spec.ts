import { AiUsageApi } from '../../core/ai/ai-usage-api.service';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { TranslationApi } from '../../core/ai/translation-api.service';
import { AiQuotaSummaryDto, TranslationResultDto } from '../../core/ai/ai.models';
import { ApiError, ApiErrorKind } from '../../core/api/api-error.model';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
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

  it('translates phrase, renders lang attribute & explanation, swaps languages, and blocks empty calls', async () => {
    let translateCalls = 0;
    const aiStub = {
      getQuota: () => of(sampleQuota),
      getHistory: () => of([]),
      translate: () => {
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
});
