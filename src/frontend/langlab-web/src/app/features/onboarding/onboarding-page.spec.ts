import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { AiApiService } from '../../core/ai/ai-api.service';
import { PlacementEvaluationResultDto, PlacementTestDto } from '../../core/ai/ai.models';
import { I18nStore } from '../../core/i18n/i18n.store';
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

  const samplePlacementTest: PlacementTestDto = {
    targetLanguage: 'es',
    instructionLocale: 'uk',
    questions: [
      {
        id: 'es-p1-a1',
        levelBand: 'A1',
        skill: 'Grammar',
        prompt: 'Hola, ___ de Ucrania.',
        options: ['estoy', 'soy', 'tengo', 'es'],
      },
      {
        id: 'es-p3-a2',
        levelBand: 'A2',
        skill: 'Grammar',
        prompt: 'Yo ___ a las siete.',
        options: ['despierto me', 'me despierto', 'se despierta', 'nos despertamos'],
      },
    ],
  };

  const samplePlacementResult: PlacementEvaluationResultDto = {
    recommendedLevel: 'B1',
    scorePercent: 70,
    correctCount: 7,
    totalQuestions: 10,
    summary: 'Рекомендований рівень — CEFR B1.',
    strengths: ['Впевнена граматика A1-A2'],
    focusAreas: ['Контраст минулих часів'],
    breakdown: [
      { levelCode: 'A1', correct: 2, total: 2 },
      { levelCode: 'A2', correct: 2, total: 2 },
      { levelCode: 'B1', correct: 2, total: 2 },
      { levelCode: 'B2', correct: 1, total: 2 },
      { levelCode: 'C1', correct: 0, total: 2 },
    ],
    model: 'gpt-4.1-nano',
    traceId: 'trace-1',
    usedAiEvaluation: true,
  };

  function setup(profileOverride?: Partial<UserProfileDto>) {
    const profile: UserProfileDto = { ...sampleProfile, ...profileOverride };
    const profileApiMock = {
      getProfile: vi.fn(() => of(profile)),
      patchProfile: vi.fn(() => of({ ...profile, version: profile.version + 1 })),
    };
    const aiApiMock = {
      getPlacementTest: vi.fn(() => of(samplePlacementTest)),
      evaluatePlacementTest: vi.fn(() => of(samplePlacementResult)),
    };

    TestBed.configureTestingModule({
      imports: [OnboardingPage],
      providers: [
        provideRouter([]),
        { provide: ProfileApiService, useValue: profileApiMock },
        { provide: AiApiService, useValue: aiApiMock },
      ],
    });

    const i18n = TestBed.inject(I18nStore);
    i18n.setLocale('uk');
    const router = TestBed.inject(Router);
    const navigateSpy = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    const sessionStore = TestBed.inject(SessionStore);
    const fixture = TestBed.createComponent(OnboardingPage);
    return { fixture, profileApiMock, aiApiMock, navigateSpy, sessionStore };
  }

  it('renders horizontal connector lines between stepper circles', async () => {
    const { fixture } = setup();
    await fixture.componentInstance.ngOnInit();
    fixture.detectChanges();

    const connectors = fixture.nativeElement.querySelectorAll('ol[aria-label="Onboarding progress"] li span.h-0\\.5');
    // 4 steps -> 3 gaps = 6 half-line segments (step1: right, step2: left+right, step3: left+right, step4: left)
    expect(connectors.length).toBe(6);
  });

  it('runs AI placement test on step 2 and applies recommended CEFR level', async () => {
    const { fixture, aiApiMock } = setup();
    const cmp = fixture.componentInstance as unknown as {
      ngOnInit: () => Promise<void>;
      startPlacementTest: () => Promise<void>;
      selectPlacementOption: (id: string, idx: number) => void;
      submitPlacementTest: () => Promise<void>;
      selectedLevel: () => string;
      placementResult: () => PlacementEvaluationResultDto | null;
    };

    await cmp.ngOnInit();
    await cmp.startPlacementTest();
    expect(aiApiMock.getPlacementTest).toHaveBeenCalledWith('es', 'uk');

    cmp.selectPlacementOption('es-p1-a1', 1);
    cmp.selectPlacementOption('es-p3-a2', 1);
    await cmp.submitPlacementTest();

    expect(aiApiMock.evaluatePlacementTest).toHaveBeenCalledTimes(1);
    expect(cmp.placementResult()?.recommendedLevel).toBe('B1');
    expect(cmp.selectedLevel()).toBe('B1');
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
