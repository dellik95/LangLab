import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AiToolsNav } from '../../features/ai/components/ai-tools-nav';
import { ENTITLEMENT_KEYS, IDENTITY_ROLES, PLAN_CODES, SessionStore } from './session.store';

describe('Subscription Plan Entitlements & UI Feature Hiding', () => {
  it('shows lesson search and the translator for Free plan students', () => {
    TestBed.configureTestingModule({
      imports: [AiToolsNav],
      providers: [provideRouter([])],
    });

    const store = TestBed.inject(SessionStore);
    store.setSession({
      accessToken: 'token-free',
      expiresAtUtc: '2026-12-03T00:00:00Z',
      user: {
        id: 'u-free',
        email: 'free@langlab.local',
        displayName: 'Free Learner',
        roles: [IDENTITY_ROLES.student],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode: PLAN_CODES.free,
        entitlements: {
          [ENTITLEMENT_KEYS.aiTutor]: false,
          [ENTITLEMENT_KEYS.aiTranslator]: false,
          [ENTITLEMENT_KEYS.aiExerciseGenerator]: false,
          [ENTITLEMENT_KEYS.speechNeuralTts]: false,
          [ENTITLEMENT_KEYS.coursesAllLevels]: true,
          [ENTITLEMENT_KEYS.srsFlashcards]: true,
          [ENTITLEMENT_KEYS.practiceUnlimited]: true,
          [ENTITLEMENT_KEYS.vocabTapTranslate]: true,
        },
      },
    });

    expect(store.planCode()).toBe(PLAN_CODES.free);
    expect(store.hasPaidPlan()).toBe(false);
    expect(store.hasAnyAiEntitlement()).toBe(false);
    expect(store.hasNeuralTts()).toBe(false);
    expect(store.hasSrsFlashcards()).toBe(true);
    expect(store.hasPracticeUnlimited()).toBe(true);
    expect(store.hasTapTranslate()).toBe(true);

    const fixture = TestBed.createComponent(AiToolsNav);
    fixture.detectChanges();
    const links = fixture.nativeElement.querySelectorAll('a');
    expect(Array.from(links, (link: HTMLAnchorElement) => link.getAttribute('href')).sort())
      .toEqual(['/app/ai-tutor', '/app/ai/translator']);
  });

  it.each(['pro', 'ultra'])('allows paid tools without team management for %s', (planCode) => {
    TestBed.configureTestingModule({
      imports: [AiToolsNav],
      providers: [provideRouter([])],
    });

    const store = TestBed.inject(SessionStore);
    store.setSession({
      accessToken: 'test-token',
      expiresAtUtc: '2026-12-03T00:00:00Z',
      user: {
        id: 'u-paid',
        email: 'test@example.com',
        displayName: 'Paid Learner',
        roles: [IDENTITY_ROLES.student],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode,
        entitlements: Object.fromEntries(Object.values(ENTITLEMENT_KEYS)
          .filter(key => key !== ENTITLEMENT_KEYS.teamManage).map(key => [key, true])),
      },
    });

    expect(store.planCode()).toBe(planCode);
    expect(store.hasPaidPlan()).toBe(true);
    expect(store.hasAnyAiEntitlement()).toBe(true);
    expect(store.hasSrsFlashcards()).toBe(true);
    expect(store.hasPracticeUnlimited()).toBe(true);
    expect(store.hasTapTranslate()).toBe(true);
    expect(store.hasNeuralTts()).toBe(true);
    expect(store.hasEntitlement(ENTITLEMENT_KEYS.teamManage)).toBe(false);

    const fixture = TestBed.createComponent(AiToolsNav);
    fixture.detectChanges();
    const links = fixture.nativeElement.querySelectorAll('a');
    expect(links.length).toBe(7);
  });

  it('denies omitted grants even on the Team plan', () => {
    const store = TestBed.inject(SessionStore);
    store.setSession({
      accessToken: 'test-token', expiresAtUtc: '2099-01-01T00:00:00Z',
      user: {
        id: 'owner', email: 'test@example.com', displayName: 'Owner', roles: [IDENTITY_ROLES.student],
        uiLocale: 'uk', activeTargetLanguage: 'es', onboardingCompleted: true, planCode: PLAN_CODES.team,
        entitlements: { [ENTITLEMENT_KEYS.aiTutor]: true },
      },
    });

    expect(store.hasEntitlement(ENTITLEMENT_KEYS.aiTutor)).toBe(true);
    expect(store.hasEntitlement(ENTITLEMENT_KEYS.teamManage)).toBe(false);
    expect(store.hasEntitlement(ENTITLEMENT_KEYS.mobileOffline)).toBe(false);
  });

  it('uses effective Administrator grants independently of the subscription', () => {
    TestBed.configureTestingModule({});
    const store = TestBed.inject(SessionStore);
    store.setSession({
      accessToken: 'token-admin',
      expiresAtUtc: '2026-12-03T00:00:00Z',
      user: {
        id: 'u-admin',
        email: 'admin@langlab.local',
        displayName: 'Admin',
        roles: [IDENTITY_ROLES.administrator],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode: PLAN_CODES.free,
        entitlements: { 'ai.tutor': true, 'team.manage': true },
      },
    });

    expect(store.hasPaidPlan()).toBe(false);
    expect(store.hasAnyAiEntitlement()).toBe(true);
    expect(store.hasEntitlement(ENTITLEMENT_KEYS.teamManage)).toBe(true);
    expect(store.hasOfflineAccess()).toBe(false);
  });
});
