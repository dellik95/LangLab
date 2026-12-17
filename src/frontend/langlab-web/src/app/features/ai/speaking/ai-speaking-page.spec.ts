import { AiUsageApi } from '../../../core/ai/ai-usage-api.service';
import { SessionStore } from '../../../core/session/session.store';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { SpeakingApi } from '../../../core/ai/speaking-api.service';
import { SpeakingPromptDto, SpeechAttemptDto } from '../../../core/ai/ai.models';
import { AiSpeakingPage } from './ai-speaking-page';

describe('AiSpeakingPage (#90 [AI3])', () => {
  const samplePrompt: SpeakingPromptDto = {
    id: 'es-rr-trill',
    targetLanguage: 'es',
    levelCode: 'A2',
    category: 'R / RR',
    targetText: 'El perro corre rápido.',
    translation: 'Собака швидко біжить.',
    pronunciationTip: 'Подвійне «rr» вібрує.',
  };

  const sampleAttempt: SpeechAttemptDto = {
    id: 'sp-1',
    targetLanguage: 'es',
    instructionLocale: 'uk',
    levelCode: 'A2',
    promptId: 'es-rr-trill',
    expectedText: 'El perro corre rápido.',
    transcript: 'El perro corre rápido.',
    overallScore: 89,
    accuracyScore: 91,
    fluencyScore: 87,
    summaryFeedback: 'Чудова вимова!',
    feedbackItems: [{ segment: 'perro', comment: 'Чітке rr.', suggestion: 'Тримай вібрацію.' }],
    hasAudio: true,
    audioUrl: '/api/ai/speech-attempts/sp-1/audio',
    status: 'Completed',
    consentAtUtc: '2026-12-02T11:30:00Z',
    createdAtUtc: '2026-12-02T11:30:00Z',
    expiresAtUtc: '2027-01-01T11:30:00Z',
    audioDeletedAtUtc: null,
    promptVersion: 'speaking-coach-v1',
    model: 'gpt-4.1-nano',
    traceId: 'trace-sp-1',
  };

  it('explains text fallback when mic permission is unavailable, evaluates attempt, and deletes audio', async () => {
    let deleteCalled = false;
    const aiStub = {
      listSpeakingPrompts: () => of([samplePrompt]),
      listSpeechAttempts: () => of([]),
      getQuota: () => of({ remainingTokens: 90000 }),
      createSpeechAttempt: () => of(sampleAttempt),
      deleteSpeechAttemptAudio: () => {
        deleteCalled = true;
        return of({ ...sampleAttempt, hasAudio: false, audioUrl: null, status: 'AudioDeleted' });
      },
    };

    TestBed.configureTestingModule({
      imports: [AiSpeakingPage],
      providers: [provideRouter([]), { provide: SpeakingApi, useValue: aiStub }, { provide: AiUsageApi, useValue: aiStub }],
    });

    TestBed.inject(SessionStore).setSession({
      accessToken: 'token', expiresAtUtc: '', user: {
        id: 'student', email: 'learner@example.com', displayName: 'Student', roles: ['Student'],
        uiLocale: 'uk', activeTargetLanguage: 'es', onboardingCompleted: true,
      },
    });
    const fixture = TestBed.createComponent(AiSpeakingPage);
    fixture.detectChanges();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    // Confirm GDPR consent checkbox
    const consent = fixture.nativeElement.querySelector('#speaking-consent-checkbox') as HTMLInputElement;
    consent.checked = true;
    consent.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    // Clicking Record in JSDOM (no MediaRecorder) triggers micDenied + text fallback mode (#90 criterion #1)
    const recordBtn = fixture.nativeElement.querySelector('ll-button button') as HTMLButtonElement;
    recordBtn.click();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('#speaking-text-fallback') as HTMLInputElement;
    expect(input).not.toBeNull();
    input.value = 'El perro corre rápido.';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('89/100');
    expect(fixture.nativeElement.textContent as string).toContain('Чудова вимова!');

    // Delete stored audio (#90 criterion #3)
    const buttons = Array.from(fixture.nativeElement.querySelectorAll('ll-button button')) as HTMLButtonElement[];
    const deleteBtn = buttons.find((b) => (b.textContent ?? '').includes('Видалити аудіо') || (b.textContent ?? '').includes('Delete audio'));
    expect(deleteBtn).toBeDefined();
    deleteBtn!.click();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    expect(deleteCalled).toBe(true);
  });
});
