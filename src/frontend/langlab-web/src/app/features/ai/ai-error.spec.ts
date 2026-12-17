import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { signal, type Type } from '@angular/core';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AiUsageApi } from '../../core/ai/ai-usage-api.service';
import { TutorApi } from '../../core/ai/tutor-api.service';
import { RoleplayApi } from '../../core/ai/roleplay-api.service';
import { ExerciseGeneratorApi } from '../../core/ai/exercise-api.service';
import { WritingApi } from '../../core/ai/writing-api.service';
import { SpeakingApi } from '../../core/ai/speaking-api.service';
import { StudyPlanApi } from '../../core/ai/study-plan-api.service';
import { learningOptionsFixture } from '../../core/languages/learning-options.fixture';
import { SessionStore } from '../../core/session/session.store';
import { AiTutorPage } from './tutor/ai-tutor-page';
import { AiRoleplayPage } from './roleplay/ai-roleplay-page';
import { AiSpeakingPage } from './speaking/ai-speaking-page';
import { AiWritingPage } from './writing/ai-writing-page';
import { AiStudyPlanPage } from './study-plan/ai-study-plan-page';
import { AiExerciseGeneratorPage } from './exercise-generator/ai-exercise-generator-page';
import { aiFailure } from './ai-error';

describe('AI problem details', () => {
  it('distinguishes cancellation, timeouts and quota limits', () => {
    expect(aiFailure(new DOMException('', 'AbortError')).key).toBe('ai.requestCancelled');
    expect(aiFailure(new HttpErrorResponse({ status: 504 })).key).toBe('ai.requestTimeout');
    expect(aiFailure(new HttpErrorResponse({ status: 429 })).key).toBe('ai.quotaReached');
  });

  const pages: [Type<unknown>, Type<unknown>, string][] = [
    [AiTutorPage, TutorApi, 'listConversations'],
    [AiRoleplayPage, RoleplayApi, 'listRoleplayScenarios'],
    [AiSpeakingPage, SpeakingApi, 'listSpeakingPrompts'],
    [AiStudyPlanPage, StudyPlanApi, 'getCurrentStudyPlan'],
    [AiWritingPage, WritingApi, 'listWritingReviews'],
    [AiExerciseGeneratorPage, ExerciseGeneratorApi, 'listExerciseSets'],
  ];
  for (const [component, api, method] of pages) {
    it('shows details and trace on ' + method + ' and clears them after a language switch', async () => {
      const problem = new HttpErrorResponse({ status: 429, error: {
        code: 'ai.quota', detail: 'Quota reached', traceId: 'problem-123',
      } });
      const language = signal('es');
      const stub = {
        getQuota: () => of(null), listRoleplaySessions: () => of([]), listSpeechAttempts: () => of([]),
        [method]: () => language() === 'es' ? throwError(() => problem)
          : of(method === 'getCurrentStudyPlan' ? { activePlan: null, draftPlan: null } : []),
      };
      TestBed.configureTestingModule({ providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: SessionStore, useValue: {
          sessionGeneration: () => 1, user: () => null, isAuthenticated: () => true,
          learningContext: () => ({ language: language() }), hasEntitlement: () => true,
        } },
        { provide: api, useValue: stub }, { provide: AiUsageApi, useValue: stub },
      ] });
      const fixture = TestBed.createComponent(component);
      fixture.detectChanges();
      TestBed.inject(HttpTestingController).match('/api/languages/options').forEach(req => req.flush(learningOptionsFixture));
      await fixture.whenStable();
      fixture.detectChanges();
      expect(fixture.nativeElement.textContent).toContain('Quota reached');
      expect(fixture.nativeElement.textContent).toContain('problem-123');
      language.set('it');
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
      expect(fixture.nativeElement.textContent).not.toContain('problem-123');
    });
  }
});
