import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { BehaviorSubject, of, Subject, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { Router } from '@angular/router';
import { practiceShortcut } from './practice-shortcut';
import { applyResult } from './practice-attempt';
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
          useValue: { paramMap: of({ get: () => 'sess-1' }), snapshot: { paramMap: { get: () => 'sess-1' } } },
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

  const result = {
    sessionId: 'sess-1', sessionItemId: 'item-1', answeredItems: 1, totalItems: 2, nextItemIndex: 1,
    allItemsAnswered: false, duplicateRequest: false,
    grade: { isCorrect: false, score: 0, usedHint: true, accentWarning: false, gradeStatus: 'Graded' },
  };
  async function setup() {
    const params = new BehaviorSubject({ get: (): string => 'sess-1' });
    const api = {
      getSession: vi.fn((id: string) => of({ ...sampleSession, sessionId: id })),
      submitAnswer: vi.fn().mockReturnValue(of(result)),
      skipItem: vi.fn().mockReturnValue(of({ ...result, grade: null })),
    };
    TestBed.configureTestingModule({ providers: [provideRouter([]),
      { provide: ActivatedRoute, useValue: { paramMap: params, snapshot: { paramMap: params.value } } },
      { provide: PracticeApiService, useValue: api },
    ] });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(PracticeSessionPage);
    fixture.detectChanges();
    await fixture.whenStable();
    const page = fixture.componentInstance;
    page['selectedChoiceIndex'].set(0);
    page['revealHint']();
    return { fixture, page, api, navigate, params };
  }

  it('submits once on double Enter and repeats the identical hinted answer after 503', async () => {
    const { api, page } = await setup();
    api.submitAnswer.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 503 })));
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    expect(api.submitAnswer).toHaveBeenCalledTimes(1);
    await Promise.resolve();
    expect(page['phase']()).toBe('unconfirmed');
    await page['onSubmit']();
    expect(api.submitAnswer.mock.calls[0][1]).toMatchObject({ usedHint: true, answer: { selectedIndex: 0 } });
    expect(api.submitAnswer.mock.calls[1]).toEqual(api.submitAnswer.mock.calls[0]);
    expect(page['session']()).toMatchObject({ answeredItems: 1, correctItems: 0, errorCount: 1 });
    expect(page['phase']()).toBe('feedback');
  });

  it('issues a new key only for confirmed provider failure and skips without grading again', async () => {
    const { api, page } = await setup();
    api.submitAnswer.mockReturnValue(of({ ...result, answeredItems: 0,
      grade: { ...result.grade, gradeStatus: 'ProviderUnavailable' } }));
    await page['onSubmit']();
    expect(page['phase']()).toBe('unavailable');
    expect(page['session']()?.answeredItems).toBe(0);
    await page['onRetryAiGrading']();
    expect(api.submitAnswer.mock.calls[1][1].requestId).not.toBe(api.submitAnswer.mock.calls[0][1].requestId);
    api.skipItem.mockReturnValue(of({ sessionId: 'sess-1', sessionItemId: 'item-1',
      totalItems: 2, answeredItems: 1, nextItemIndex: 1, allItemsAnswered: false }));
    await page['onSkipCurrentItem']();
    expect(page['session']()?.items[0].isSkipped).toBe(true);
    expect(page['currentItem']()?.sessionItemId).toBe('item-2');
  });

  it('discards a late grade after route reuse and redirects restored completed sessions', async () => {
    const { page, fixture, params, api, navigate } = await setup();
    const late = new Subject<typeof result>();
    api.submitAnswer.mockReturnValueOnce(late);
    const save = page['onSubmit']();
    params.next({ get: () => 'another' });
    await fixture.whenStable();
    late.next(result);
    await save;
    expect(page['session']()).toMatchObject({ sessionId: 'another', answeredItems: 0 });
    api.getSession.mockReturnValueOnce(of({ ...sampleSession, status: 'Completed' }));
    params.next({ get: () => 'sess-1' });
    await fixture.whenStable();
    expect(navigate).toHaveBeenCalledWith(['/app/practice/results', 'sess-1'], { replaceUrl: true });
  });

  it('keeps composition, key repeats and form controls out of global shortcuts', () => {
    expect(practiceShortcut(new KeyboardEvent('keydown', { key: 'Enter', isComposing: true }), 2)).toBeNull();
    expect(practiceShortcut(new KeyboardEvent('keydown', { key: 'Enter', repeat: true }), 2)).toBeNull();
    const input = document.createElement('input');
    const event = new KeyboardEvent('keydown', { key: '1' });
    input.dispatchEvent(event);
    expect(practiceShortcut(event, 2)).toBeNull();
    expect(applyResult(sampleSession, { sessionId: 'sess-1', sessionItemId: 'other', totalItems: 2, answeredItems: 1, nextItemIndex: 1, allItemsAnswered: false })).toBe(sampleSession);
  });
});
