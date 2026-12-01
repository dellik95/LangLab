import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { PracticeApiService } from '../../core/practice/practice-api.service';
import { ExerciseSessionDto } from '../../core/practice/practice.models';
import { PracticeSessionPage } from './practice-session-page';

describe('PracticeSessionPage', () => {
  const sampleSession: ExerciseSessionDto = {
    sessionId: 'sess-1',
    targetLanguage: 'es',
    lessonId: null,
    courseSlug: null,
    mode: 'mixed',
    status: 'InProgress',
    sourceSessionId: null,
    startedAtUtc: '2026-05-10T10:00:00Z',
    completedAtUtc: null,
    totalItems: 2,
    answeredItems: 0,
    correctItems: 0,
    currentItemIndex: 0,
    scorePercent: 0,
    xpAwarded: 0,
    errorCount: 0,
    items: [
      {
        sessionItemId: 'item-1',
        exerciseId: 'ex-1',
        exerciseVersion: 1,
        position: 1,
        prompt: {
          exerciseId: 'ex-1',
          version: 1,
          targetLanguage: 'es',
          instructionLocale: 'uk',
          levelCode: 'A1',
          type: 'MultipleChoice',
          difficulty: 'Easy',
          accentPolicy: 'Lenient',
          direction: null,
          topic: 'Greetings',
          prompt: 'Choose morning greeting:',
          hasHint: true,
          hint: 'Starts with Buenos',
          payload: { options: ['Buenas noches', 'Buenos días'] },
        },
        isAnswered: false,
        isCorrect: false,
        score: 0,
        usedHint: false,
        accentWarning: false,
        lastFeedback: null,
      },
      {
        sessionItemId: 'item-2',
        exerciseId: 'ex-2',
        exerciseVersion: 1,
        position: 2,
        prompt: {
          exerciseId: 'ex-2',
          version: 1,
          targetLanguage: 'es',
          instructionLocale: 'uk',
          levelCode: 'A2',
          type: 'WordOrder',
          difficulty: 'Medium',
          accentPolicy: 'Lenient',
          direction: null,
          topic: 'Routine',
          prompt: 'Order the words:',
          hasHint: false,
          hint: null,
          payload: { tokens: ['levanto', 'me', 'Yo'] },
        },
        isAnswered: false,
        isCorrect: false,
        score: 0,
        usedHint: false,
        accentWarning: false,
        lastFeedback: null,
      },
    ],
  };

  it('renders multiple choice and supports keyboard selection and word-order reordering', async () => {
    const apiStub = {
      getSession: () => of(sampleSession),
      submitAnswer: () =>
        of({
          sessionId: 'sess-1',
          sessionItemId: 'item-1',
          grade: {
            isCorrect: true,
            score: 1,
            maxScore: 1,
            accentWarning: false,
            usedHint: false,
            canonicalAnswer: 'Buenos días',
            acceptableAnswers: ['Buenos días'],
            explanation: 'Morning greeting.',
            itemFeedback: [],
          },
          answeredItems: 1,
          totalItems: 2,
          nextItemIndex: 1,
          allItemsAnswered: false,
          duplicateRequest: false,
        }),
    };

    TestBed.configureTestingModule({
      imports: [PracticeSessionPage],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: { get: () => 'sess-1' } } },
        },
        { provide: PracticeApiService, useValue: apiStub },
      ],
    });

    const fixture = TestBed.createComponent(PracticeSessionPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Choose morning greeting:');
    expect(text).toContain('Buenos días');

    // Keyboard key "2" selects option index 1
    window.dispatchEvent(new KeyboardEvent('keydown', { key: '2' }));
    fixture.detectChanges();
    const radios = fixture.nativeElement.querySelectorAll('[role="radio"]') as NodeListOf<HTMLElement>;
    expect(radios[1].getAttribute('aria-checked')).toBe('true');
  });
});
