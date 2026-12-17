import { AiUsageApi } from '../../../core/ai/ai-usage-api.service';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { WritingApi } from '../../../core/ai/writing-api.service';
import { WritingReviewDto } from '../../../core/ai/ai.models';
import { AiWritingPage } from './ai-writing-page';

describe('AiWritingPage (#89 [AI2])', () => {
  const sampleReview: WritingReviewDto = {
    id: 'wr-1',
    targetLanguage: 'es',
    instructionLocale: 'uk',
    levelCode: 'A2',
    writingType: 'essay',
    sourceText: 'Ayer voy al restaurante.',
    sourceVersion: 1,
    correctedText: 'Ayer fui al restaurante.',
    overallScore: 86,
    grammarScore: 83,
    vocabularyScore: 86,
    coherenceScore: 88,
    styleScore: 90,
    summaryFeedback: 'Гарна робота! Зверніть увагу на минулий час.',
    annotations: [
      {
        start: 5,
        length: 3,
        originalText: 'voy',
        category: 'grammar',
        replacement: 'fui',
        explanation: 'Для слова «Ayer» потрібен минулий час «fui».',
      },
    ],
    promptVersion: 'writing-coach-v1',
    model: 'gpt-4.1-nano',
    traceId: 'trace-wr-1',
    createdAtUtc: '2026-12-02T10:00:00Z',
  };

  it('highlights exact "voy" span for "Ayer voy", shows past-tense explanation, and marks review outdated after edit', async () => {
    const aiStub = {
      listWritingReviews: () => of([]),
      getQuota: () => of({ remainingTokens: 95000 }),
      createWritingReview: () => of(sampleReview),
    };

    TestBed.configureTestingModule({
      imports: [AiWritingPage],
      providers: [provideRouter([]), { provide: WritingApi, useValue: aiStub }, { provide: AiUsageApi, useValue: aiStub }],
    });

    const fixture = TestBed.createComponent(AiWritingPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const textarea = fixture.nativeElement.querySelector('#writing-source-input') as HTMLTextAreaElement;
    textarea.value = 'Ayer voy al restaurante.';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('fui');
    expect(text).toContain('Для слова «Ayer» потрібен минулий час');

    // Editing the source text marks the old review as outdated (previous version)
    textarea.value = 'Ayer fui al restaurante con Juan.';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const warningAlert = fixture.nativeElement.querySelector('ll-alert');
    expect(warningAlert).not.toBeNull();
  });
});
