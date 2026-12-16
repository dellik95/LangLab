import { SessionStore } from '../../../core/session/session.store';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AiApiService } from '../../../core/ai/ai-api.service';
import {
  AiConversationSummaryDto,
  AiQuotaSummaryDto,
  SendTutorMessageResponse,
} from '../../../core/ai/ai.models';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { AiTutorPage } from './ai-tutor-page';

describe('AiTutorPage (#40 [A03])', () => {
  const sampleQuota: AiQuotaSummaryDto = {
    agentKey: 'tutor',
    periodKey: '2026-12',
    monthlyTokenLimit: 100000,
    usedTokens: 500,
    reservedTokens: 0,
    remainingTokens: 99500,
    monthlySpendCapUsd: 5.0,
    spentUsd: 0.0005,
    provider: 'AzureOpenAI',
    region: 'swedencentral',
    euDataResidencyEnforced: true,
  };

  const sampleConv: AiConversationSummaryDto = {
    id: 'conv-1',
    targetLanguage: 'es',
    instructionLocale: 'uk',
    levelCode: 'A2',
    mode: 'practice',
    title: 'Практика з AI · A2',
    lastMessagePreview: '¡Muy buen intento!',
    messageCount: 2,
    createdAtUtc: '2026-12-02T10:00:00Z',
    updatedAtUtc: '2026-12-02T10:00:05Z',
  };

  const sampleReply: SendTutorMessageResponse = {
    conversation: sampleConv,
    userMessage: {
      id: 'm1',
      conversationId: 'conv-1',
      role: 'User',
      sequence: 1,
      content: 'Hola, soy en Madrid',
      state: 'Completed',
      clientMessageId: 'cid-1',
      explanation: null,
      corrections: [],
      tips: [],
      usefulVocabulary: [],
      followUpPrompts: [],
      promptVersion: null,
      model: null,
      traceId: 'trace-1',
      errorCode: null,
      createdAtUtc: '2026-12-02T10:00:01Z',
    },
    assistantMessage: {
      id: 'm2',
      conversationId: 'conv-1',
      role: 'Assistant',
      sequence: 2,
      content: '¡Muy buen intento! Usa «estoy en Madrid».',
      state: 'Completed',
      clientMessageId: null,
      explanation: 'Для місця розташування вживається estar.',
      corrections: [{ original: 'soy en', corrected: 'estoy en', reason: 'Місце розташування — estar' }],
      tips: ['Запам’ятай правило estar для локації.'],
      usefulVocabulary: [{ term: 'por supuesto', translation: 'звісно', example: '¡Por supuesto!' }],
      followUpPrompts: ['Estoy en Madrid ahora.'],
      promptVersion: 'tutor-v1',
      model: 'gpt-4.1-nano',
      traceId: 'trace-1',
      errorCode: null,
      createdAtUtc: '2026-12-02T10:00:02Z',
    },
    fromIdempotentCache: false,
  };

  it('shows lesson search without loading tutor conversations on a plan without AI', () => {
    const listConversations = vi.fn();
    TestBed.configureTestingModule({
      imports: [AiTutorPage],
      providers: [
        provideRouter([]),
        { provide: SessionStore, useValue: { user: () => null, learningContext: () => ({ language: 'es' }), hasEntitlement: () => false } },
        { provide: AiApiService, useValue: { listConversations } },
      ],
    });
    const fixture = TestBed.createComponent(AiTutorPage);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('ll-ai-rag-workflow-panel')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('#tutor-message-input')).toBeNull();
    expect(listConversations).not.toHaveBeenCalled();
  });

  it('creates conversation, sends message with clientMessageId, and renders corrections, tips, and aria-live log', async () => {
    let sentClientMessageId = '';
    const aiStub = {
      listConversations: () => of([]),
      getQuota: () => of(sampleQuota),
      createConversation: () => of(sampleConv),
      sendTutorMessage: (_id: string, req: { content: string; clientMessageId: string }) => {
        sentClientMessageId = req.clientMessageId;
        return of(sampleReply);
      },
      getConversationMessages: () => of({ conversation: sampleConv, messages: [] }),
    };

    TestBed.configureTestingModule({
      imports: [AiTutorPage],
      providers: [
        provideRouter([]),
        { provide: SessionStore, useValue: { user: () => null, learningContext: () => ({ language: 'es' }), isAuthenticated: () => true,
          accessToken: () => null, hasEntitlement: () => true } },
        { provide: AiApiService, useValue: aiStub },
        { provide: VocabularyApiService, useValue: { saveWord: () => of({}) } },
      ],
    });

    const fixture = TestBed.createComponent(AiTutorPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const logEl = fixture.nativeElement.querySelector('[role="log"][aria-live="polite"]') as HTMLElement | null;
    expect(logEl).not.toBeNull();

    const textarea = fixture.nativeElement.querySelector('#tutor-message-input') as HTMLTextAreaElement;
    textarea.value = 'Hola, soy en Madrid';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(sentClientMessageId.length).toBeGreaterThan(5);
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('¡Muy buen intento!');
    expect(text).toContain('estoy en');
    expect(text).toContain('por supuesto');
  });
});
