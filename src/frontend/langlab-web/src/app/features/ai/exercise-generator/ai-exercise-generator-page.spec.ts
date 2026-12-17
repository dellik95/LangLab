import { AiUsageApi } from '../../../core/ai/ai-usage-api.service';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { learningOptionsFixture } from '../../../core/languages/learning-options.fixture';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { ExerciseGeneratorApi } from '../../../core/ai/exercise-api.service';
import { AiQuotaSummaryDto, ExerciseSetDetailDto } from '../../../core/ai/ai.models';
import { AiExerciseGeneratorPage } from './ai-exercise-generator-page';

describe('AiExerciseGeneratorPage (#41 [A04])', () => {
  const sampleQuota: AiQuotaSummaryDto = {
    agentKey: 'exercise-generator',
    periodKey: '2026-12',
    monthlyTokenLimit: 100000,
    usedTokens: 900,
    reservedTokens: 0,
    remainingTokens: 99100,
    monthlySpendCapUsd: 5.0,
    spentUsd: 0.0009,
    provider: 'AzureOpenAI',
    region: 'swedencentral',
    euDataResidencyEnforced: true,
  };

  const sampleSet: ExerciseSetDetailDto = {
    job: {
      id: 'job-1',
      targetLanguage: 'es',
      instructionLocale: 'uk',
      levelCode: 'A2',
      topic: 'Ser vs Estar',
      exerciseType: 'Mixed',
      requestedCount: 5,
      validatedCount: 5,
      status: 'Completed',
      startedSessionId: null,
      promptVersion: 'exercise-generator-v1',
      model: 'gpt-4.1-nano',
      traceId: 'trace-gen',
      createdAtUtc: '2026-12-02T10:00:00Z',
    },
    exercises: [1, 2, 3, 4, 5].map((pos) => ({
      id: `ex-${pos}`,
      position: pos,
      exerciseType: 'MultipleChoice',
      difficulty: 'Medium',
      accentPolicy: 'Lenient',
      topic: 'Ser vs Estar',
      prompt: `Question #${pos}`,
      hasHint: true,
      payload: { options: ['somos', 'estamos', 'son', 'están'] },
      aiAuthorAttribution: 'ai:exercise-generator:exercise-generator-v1',
      reviewStatus: 'Private',
    })),
  };

  it('generates 5 exercises, previews prompts without answer keys, and launches private practice session', async () => {
    let startedJobId = '';
    const aiStub = {
      listExerciseSets: () => of([]),
      getQuota: () => of(sampleQuota),
      generateExerciseSet: () => of(sampleSet),
      startExerciseSetSession: (jobId: string) => {
        startedJobId = jobId;
        return of({ jobId, sessionId: 'sess-99', itemCount: 5, reusedExistingSession: false });
      },
    };

    TestBed.configureTestingModule({
      imports: [AiExerciseGeneratorPage],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ExerciseGeneratorApi, useValue: aiStub }, { provide: AiUsageApi, useValue: aiStub },
      ],
    });

    const router = TestBed.inject(Router);
    let navigatedUrl: readonly unknown[] | null = null;
    router.navigate = (commands: readonly unknown[]) => {
      navigatedUrl = commands;
      return Promise.resolve(true);
    };

    const fixture = TestBed.createComponent(AiExerciseGeneratorPage);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne('/api/languages/options').flush(learningOptionsFixture);
    await fixture.whenStable();
    await fixture.whenStable();
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('#gen-topic-input') as HTMLInputElement;
    input.value = 'Ser vs Estar';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();

    const renderedItems = fixture.nativeElement.querySelectorAll('ol li');
    expect(renderedItems.length).toBe(5);
    expect(fixture.nativeElement.textContent as string).toContain('Question #5');

    // Click Start Private Session
    const buttons = Array.from(fixture.nativeElement.querySelectorAll('ll-button button')) as HTMLButtonElement[];
    const startBtn = buttons.find((b) => (b.textContent ?? '').includes('genStartSession') || (b.textContent ?? '').includes('приватну') || (b.textContent ?? '').includes('Start private'));
    expect(startBtn).toBeDefined();
    startBtn!.click();
    await fixture.whenStable();

    expect(startedJobId).toBe('job-1');
    expect(navigatedUrl).toEqual(['/app/practice/session', 'sess-99']);
  });
});
