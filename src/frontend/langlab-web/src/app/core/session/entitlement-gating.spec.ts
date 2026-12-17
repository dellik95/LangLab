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
          [ENTITLEMENT_KEYS.srsFlashcards]: false,
          [ENTITLEMENT_KEYS.practiceUnlimited]: false,
          [ENTITLEMENT_KEYS.vocabTapTranslate]: false,
        },
      },
    });

    expect(store.planCode()).toBe(PLAN_CODES.free);
    expect(store.isPremiumOrHigher()).toBe(false);
    expect(store.hasAnyAiEntitlement()).toBe(false);
    expect(store.hasSrsFlashcards()).toBe(false);
    expect(store.hasPracticeUnlimited()).toBe(false);
    expect(store.hasTapTranslate()).toBe(false);

    const fixture = TestBed.createComponent(AiToolsNav);
    fixture.detectChanges();
    const links = fixture.nativeElement.querySelectorAll('a');
    expect(Array.from(links, (link: HTMLAnchorElement) => link.getAttribute('href')).sort())
      .toEqual(['/app/ai-tutor', '/app/ai/translator']);
  });

  it.each(['premium', 'pro', 'ultra'])('allows paid tools without team management for %s', (planCode) => {
    TestBed.configureTestingModule({
      imports: [AiToolsNav],
      providers: [provideRouter([])],
    });

    const store = TestBed.inject(SessionStore);
    store.setSession({
      accessToken: 'token-premium',
      expiresAtUtc: '2026-12-03T00:00:00Z',
      user: {
        id: 'u-premium',
        email: 'premium@langlab.local',
        displayName: 'Premium Learner',
        roles: [IDENTITY_ROLES.student],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode,
      },
    });

    expect(store.planCode()).toBe(planCode === 'premium' ? PLAN_CODES.pro : planCode);
    expect(store.isPremiumOrHigher()).toBe(true);
    expect(store.hasAnyAiEntitlement()).toBe(true);
    expect(store.hasSrsFlashcards()).toBe(true);
    expect(store.hasPracticeUnlimited()).toBe(true);
    expect(store.hasTapTranslate()).toBe(true);
    expect(store.hasEntitlement(ENTITLEMENT_KEYS.teamManage)).toBe(false);

    const fixture = TestBed.createComponent(AiToolsNav);
    fixture.detectChanges();
    const links = fixture.nativeElement.querySelectorAll('a');
    expect(links.length).toBe(7);
  });

  it('grants all entitlements to Administrators regardless of planCode', () => {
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
      },
    });

    expect(store.isPremiumOrHigher()).toBe(true);
    expect(store.hasAnyAiEntitlement()).toBe(true);
    expect(store.hasEntitlement(ENTITLEMENT_KEYS.teamManage)).toBe(true);
  });
});
