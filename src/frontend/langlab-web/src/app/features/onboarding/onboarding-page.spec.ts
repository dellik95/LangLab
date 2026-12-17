import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom, of } from 'rxjs';
import { PlacementEvaluationResultDto } from '../../core/ai/ai.models';
import { I18nStore } from '../../core/i18n/i18n.store';
import { PlacementApiService, PlacementAttemptDto } from '../../core/learning/placement-api.service';
import { ProfileApiService, UserProfileDto } from '../../core/profile/profile-api.service';
import { SessionStore } from '../../core/session/session.store';
import { OnboardingPage } from './onboarding-page';

describe('OnboardingPage (stepper lines, AI placement test, /app redirect)', () => {
  const sampleProfile: UserProfileDto = {
    userId: 'u-1',
    email: 'learner@langlab.dev',
    displayName: 'Test Learner',
    uiLocale: 'uk',
    nativeLanguage: 'uk',
    timezone: 'Europe/Kyiv',
    theme: 'System',
    activeTargetLanguage: 'es',
    version: 1,
    activeLanguageProfile: {
      targetLanguage: 'es',
      goals: ['travel'],
      levelScale: 'CEFR',
      levelCode: 'A1',
      interests: ['food'],
      dailyMinutes: 15,
      onboardingStep: 'Goals',
      completedAtUtc: null,
      version: 1,
    },
  };

  function setup(profileOverride?: Partial<UserProfileDto>) {
    const profile: UserProfileDto = { ...sampleProfile, ...profileOverride };
    const profileApiMock = {
      getProfile: vi.fn(() => of(profile)),
      patchProfile: vi.fn(() => of({ ...profile, version: profile.version + 1 })),
    };
    const startedAttempt: PlacementAttemptDto = {
      attemptId: 'att-1',
      targetLanguage: 'es',
      instructionLocale: 'uk',
      status: 'InProgress',
      currentBand: 'A2',
      answeredCount: 0,
      totalPlannedQuestions: 2,
      nextQuestion: {
        id: 'es-a2-1',
        levelBand: 'A2',
        skill: 'grammar',
        prompt: 'Ayer nosotros ___ a Madrid.',
        context: null,
        options: ['vamos', 'fuimos', 'íbamos', 'iremos'],
      },
      readyToFinish: false,
      recommendedLevel: null,
      scorePercent: 0,
      correctCount: 0,
      summary: null,
      strengths: [],
      focusAreas: [],
      breakdown: [],
      startedAtUtc: '2026-12-06T10:00:00Z',
      completedAtUtc: null,
    };
    const finishedAttempt: PlacementAttemptDto = {
      ...startedAttempt,
      status: 'Completed',
      answeredCount: 2,
      nextQuestion: null,
      readyToFinish: false,
      recommendedLevel: 'B1',
      scorePercent: 75,
      correctCount: 2,
      summary: 'Рекомендований рівень — CEFR B1.',
      strengths: ['A2 mastery'],
      focusAreas: ['B1 verbs'],
      breakdown: [{ levelCode: 'A2', correct: 2, total: 2 }],
      completedAtUtc: '2026-12-06T10:02:00Z',
    };
    const learningApiMock = {
      getLatestPlacement: vi.fn(() => of(null)),
      startOrResumePlacement: vi.fn(() => of(startedAttempt)),
      submitPlacementAnswer: vi.fn(() =>
        of({ ...startedAttempt, answeredCount: 1, currentBand: 'B1', readyToFinish: true, nextQuestion: null }),
      ),
      finishPlacement: vi.fn(() => of(finishedAttempt)),
    };

    TestBed.configureTestingModule({
      imports: [OnboardingPage],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        { provide: ProfileApiService, useValue: profileApiMock },
        { provide: PlacementApiService, useValue: learningApiMock },
      ],
    });

    const i18n = TestBed.inject(I18nStore);
    i18n.setLocale('uk');
    const router = TestBed.inject(Router);
    const navigateSpy = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    const sessionStore = TestBed.inject(SessionStore);
    sessionStore.setSession({
      accessToken: 'test', expiresAtUtc: '', user: {
        id: 'u-1', displayName: 'Student', email: 'test@example.com', roles: ['Student'],
        uiLocale: 'uk', activeTargetLanguage: 'es', onboardingCompleted: false,
      },
    });
    const fixture = TestBed.createComponent(OnboardingPage);
    return { fixture, profileApiMock, learningApiMock, navigateSpy, sessionStore };
  }

  it('renders horizontal connector lines between stepper circles', async () => {
    const { fixture } = setup();
    await fixture.componentInstance.ngOnInit();
    fixture.detectChanges();

    const connectors = fixture.nativeElement.querySelectorAll('ol[aria-label] li span.h-0\\.5');
    // 4 steps -> 3 gaps = 6 half-line segments (step1: right, step2: left+right, step3: left+right, step4: left)
    expect(connectors.length).toBe(6);
  });

  it('runs persistent adaptive placement test on step 2 and applies recommended CEFR level', async () => {
    const { fixture, learningApiMock } = setup();
    const cmp = fixture.componentInstance as unknown as {
      placement: import('./onboarding-placement').OnboardingPlacement;
      ngOnInit: () => Promise<void>;
      startPlacementTest: () => Promise<void>;
      selectedAdaptiveOption: { set: (idx: number) => void };
      nextPlacementQuestion: () => Promise<void>;
      submitPlacementTest: () => Promise<void>;
      selectedLevel: () => string;
      placementResult: () => PlacementEvaluationResultDto | null;
    };

    await cmp.ngOnInit();
    await cmp.placement.startPlacementTest();
    expect(learningApiMock.startOrResumePlacement).toHaveBeenCalledTimes(1);

    cmp.placement.selectedAdaptiveOption.set(1);
    await cmp.placement.nextPlacementQuestion();
    expect(learningApiMock.submitPlacementAnswer).toHaveBeenCalledWith('att-1', 'es-a2-1', 1, undefined, false);

    await cmp.placement.submitPlacementTest();
    expect(learningApiMock.finishPlacement).toHaveBeenCalledTimes(1);
    expect(cmp.placement.placementResult()?.recommendedLevel).toBe('B1');
    expect(cmp.selectedLevel()).toBe('B1');
  });

  it('sends the written response from the Spanish text field', async () => {
    const { fixture, learningApiMock } = setup({
      activeLanguageProfile: { ...sampleProfile.activeLanguageProfile, onboardingStep: 'Goals' },
    });
    const started = await firstValueFrom(learningApiMock.startOrResumePlacement());
    learningApiMock.startOrResumePlacement.mockReturnValue(of({
      ...started, nextQuestion: { id: 'mix-6', levelBand: 'B1', skill: 'writing', kind: 'phrase',
        prompt: 'Завершіть фразу', context: 'Si pudiera viajar mañana, …', options: [] },
    }));
    const cmp = fixture.componentInstance as unknown as {
      placement: import('./onboarding-placement').OnboardingPlacement;
      ngOnInit(): Promise<void>;
      selectedLevel: () => string;
    };
    await cmp.ngOnInit();
    await cmp.placement.startPlacementTest();
    fixture.detectChanges();
    const input = fixture.nativeElement.querySelector('textarea[lang="es"]') as HTMLTextAreaElement;
    expect(fixture.nativeElement.textContent).toContain('Si pudiera viajar mañana');
    input.value = 'iría a Sevilla.';
    input.dispatchEvent(new Event('input'));
    await cmp.placement.nextPlacementQuestion();
    expect(learningApiMock.submitPlacementAnswer).toHaveBeenCalledWith('att-1', 'mix-6', null, 'iría a Sevilla.', false);
  });

  it('keeps choices on back, ignores repeated submits and sends only the active step', async () => {
    const { fixture, profileApiMock } = setup({ activeLanguageProfile: {
      ...sampleProfile.activeLanguageProfile, onboardingStep: 'NotStarted',
    } });
    const page = fixture.componentInstance as unknown as {
      ngOnInit(): Promise<void>; step(): number; toggleGoal(value: string): void; selectedGoals(): string[];
      saveAndContinue(): Promise<void>; goBack(): void;
    };
    await page.ngOnInit();
    page.toggleGoal('study');
    const saving = page.saveAndContinue();
    page.goBack();
    await Promise.all([saving, page.saveAndContinue()]);
    expect(profileApiMock.patchProfile).toHaveBeenCalledTimes(1);
    expect(profileApiMock.patchProfile).toHaveBeenCalledWith({
      expectedVersion: 1, activeTargetLanguage: 'es', goals: ['travel', 'study'], onboardingStep: 'Goals',
    });
    expect(page.step()).toBe(2);
    page.goBack();
    expect(page.step()).toBe(1);
    expect(page.selectedGoals()).toEqual(['travel', 'study']);
  });

  it('blocks invalid time zones and clears placement when switching language', async () => {
    const { fixture, profileApiMock } = setup({ activeLanguageProfile: {
      ...sampleProfile.activeLanguageProfile, onboardingStep: 'Interests',
    } });
    const page = fixture.componentInstance as unknown as {
      ngOnInit(): Promise<void>; step(): number; timezone: { set(zone: string): void };
      saveAndContinue(): Promise<void>; setTargetLanguage(code: string): void;
      placement: { responseText: { (): string; set(text: string): void } };
    };
    await page.ngOnInit();
    page.timezone.set('Missing/City');
    await page.saveAndContinue();
    expect(profileApiMock.patchProfile).not.toHaveBeenCalled();
    page.placement.responseText.set('Spanish answer');
    page.setTargetLanguage('fr');
    expect(page.placement.responseText()).toBe('');
    expect(page.step()).toBe(1);
  });

  it('navigates to /app (student dashboard) when skipping or finishing onboarding', async () => {
    const { fixture, navigateSpy } = setup({
      activeLanguageProfile: {
        ...sampleProfile.activeLanguageProfile,
        onboardingStep: 'Interests',
      },
    });
    const cmp = fixture.componentInstance as unknown as {
      ngOnInit: () => Promise<void>;
      skipOnboarding: () => Promise<void>;
      saveAndContinue: () => Promise<void>;
    };

    await cmp.ngOnInit();
    await cmp.skipOnboarding();
    expect(navigateSpy).toHaveBeenCalledWith('/app');

    navigateSpy.mockClear();
    await cmp.saveAndContinue();
    expect(navigateSpy).toHaveBeenCalledWith('/app');
  });
});
