import { AiUsageApi } from '../../../core/ai/ai-usage-api.service';
import { vi } from 'vitest';
import { SessionStore } from '../../../core/session/session.store';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { RoleplayApi } from '../../../core/ai/roleplay-api.service';
import {
  RoleplayScenarioDto,
  RoleplaySessionDetailDto,
  SendRoleplayMessageResponse,
} from '../../../core/ai/ai.models';
import { AiRoleplayPage } from './ai-roleplay-page';

describe('AiRoleplayPage (#88 [AI1])', () => {
  const scenario: RoleplayScenarioDto = {
    id: 'restaurant-madrid',
    version: 1,
    targetLanguage: 'es',
    levelCode: 'A1',
    title: 'У ресторані в Мадриді',
    description: 'Замовте страву і попросіть рахунок.',
    studentRole: 'Гість',
    agentRole: 'Офіціант',
    goal: 'Замовити обід і попросити рахунок.',
    openingLine: '¡Buenas tardes! ¿Qué desea tomar?',
    missions: [
      { id: 'greet', label: 'Привітатися', completed: false },
      { id: 'order', label: 'Замовити страву', completed: false },
      { id: 'bill', label: 'Попросити рахунок', completed: false },
    ],
  };

  const startedSession: RoleplaySessionDetailDto = {
    id: 'rp-1',
    scenario,
    conversationId: 'conv-rp-1',
    status: 'Active',
    missions: scenario.missions,
    messages: [
      {
        id: 'm0',
        conversationId: 'conv-rp-1',
        role: 'Assistant',
        sequence: 1,
        content: scenario.openingLine,
        state: 'Completed',
        clientMessageId: null,
        explanation: null,
        corrections: [],
        tips: [],
        usefulVocabulary: [],
        followUpPrompts: [],
        promptVersion: 'scenario-opening',
        model: 'scenario',
        traceId: null,
        errorCode: null,
        createdAtUtc: '2026-12-02T10:00:00Z',
      },
    ],
    summary: null,
    createdAtUtc: '2026-12-02T10:00:00Z',
    updatedAtUtc: '2026-12-02T10:00:00Z',
    finishedAtUtc: null,
  };

  const finishedSession: RoleplaySessionDetailDto = {
    ...startedSession,
    status: 'Completed',
    missions: scenario.missions.map((m) => ({ ...m, completed: true })),
    summary: {
      overallScore: 92,
      goalAchieved: true,
      strongPhrases: ['¿Me podría traer la cuenta, por favor?'],
      improvementTips: ['Використовуйте «por favor».'],
      nextStepHint: 'Спробуйте сценарій готелю.',
      completedMissionIds: ['greet', 'order', 'bill'],
    },
    finishedAtUtc: '2026-12-02T10:05:00Z',
  };

  it('switches scenarios when the active learner language changes', async () => {
    const listRoleplayScenarios = vi.fn(() => of([]));
    TestBed.configureTestingModule({
      imports: [AiRoleplayPage],
      providers: [provideRouter([]), { provide: AiUsageApi, useValue: { getQuota: () => of(null) } }, { provide: RoleplayApi, useValue: {
        listRoleplayScenarios, listRoleplaySessions: () => of([]), getQuota: () => of(null),
      } }],
    });
    const session = TestBed.inject(SessionStore);
    session.setSession({
      accessToken: 'token', expiresAtUtc: '', user: {
        id: 'student', email: 'learner@example.com', displayName: 'Student', roles: ['Student'],
        uiLocale: 'uk', activeTargetLanguage: 'de', onboardingCompleted: true,
      },
    });
    const fixture = TestBed.createComponent(AiRoleplayPage);
    fixture.detectChanges();
    await fixture.whenStable();
    expect(listRoleplayScenarios).toHaveBeenCalledWith('de', expect.any(String));
    session.updateUser({ ...session.user()!, activeTargetLanguage: 'it' });
    fixture.detectChanges();
    await fixture.whenStable();
    expect(listRoleplayScenarios).toHaveBeenLastCalledWith('it', expect.any(String));
  });

  it('starts restaurant scenario, sends turn, and displays finish summary', async () => {
    const turnResponse: SendRoleplayMessageResponse = {
      session: {
        ...startedSession,
        missions: [
          { id: 'greet', label: 'Привітатися', completed: true },
          { id: 'order', label: 'Замовити страву', completed: true },
          { id: 'bill', label: 'Попросити рахунок', completed: false },
        ],
        messages: [
          ...startedSession.messages,
          {
            ...startedSession.messages[0],
            id: 'm1',
            role: 'User',
            sequence: 2,
            content: 'Hola, quisiera una paella.',
          },
          {
            ...startedSession.messages[0],
            id: 'm2',
            role: 'Assistant',
            sequence: 3,
            content: '¡Excelente elección!',
          },
        ],
      },
      userMessage: startedSession.messages[0],
      assistantMessage: startedSession.messages[0],
      fromIdempotentCache: false,
    };

    const aiStub = {
      listRoleplayScenarios: () => of([scenario]),
      listRoleplaySessions: () => of([]),
      getQuota: () => of({ remainingTokens: 90000 }),
      startRoleplaySession: () => of(startedSession),
      sendRoleplayMessage: () => of(turnResponse),
      finishRoleplaySession: () => of(finishedSession),
    };

    TestBed.configureTestingModule({
      imports: [AiRoleplayPage],
      providers: [provideRouter([]), { provide: RoleplayApi, useValue: aiStub }, { provide: AiUsageApi, useValue: aiStub }],
    });

    TestBed.inject(SessionStore).setSession({
      accessToken: 'token', expiresAtUtc: '', user: {
        id: 'student', email: 'learner@example.com', displayName: 'Student', roles: ['Student'],
        uiLocale: 'uk', activeTargetLanguage: 'es', onboardingCompleted: true,
      },
    });
    const fixture = TestBed.createComponent(AiRoleplayPage);
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, 0));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('У ресторані в Мадриді');

    const startBtn = fixture.nativeElement.querySelector('article ll-button button') as HTMLButtonElement;
    startBtn.click();
    await new Promise((resolve) => setTimeout(resolve, 0));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('¡Buenas tardes!');

    const textarea = fixture.nativeElement.querySelector('#roleplay-message-input') as HTMLTextAreaElement;
    textarea.value = 'Hola, quisiera una paella.';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await new Promise((resolve) => setTimeout(resolve, 0));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('¡Excelente elección!');
    expect(fixture.nativeElement.textContent as string).toContain('2/3');

    // Finish session
    const finishBtn = fixture.nativeElement.querySelector('header ll-button button') as HTMLButtonElement;
    finishBtn.click();
    await new Promise((resolve) => setTimeout(resolve, 0));
    await fixture.whenStable();
    fixture.detectChanges();

    const finalText = fixture.nativeElement.textContent as string;
    expect(finalText).toContain('92/100');
    expect(finalText).toContain('¿Me podría traer la cuenta, por favor?');
  });
});
