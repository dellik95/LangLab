import { computed } from '@angular/core';
import { patchState, signalStore, withComputed, withMethods, withState } from '@ngrx/signals';

export const IDENTITY_ROLES = {
  student: 'Student',
  administrator: 'Administrator',
  editor: 'Editor',
  reviewer: 'Reviewer',
  publisher: 'Publisher',
  support: 'Support',
} as const;

export const STAFF_ROLES: readonly string[] = [
  IDENTITY_ROLES.administrator,
  IDENTITY_ROLES.editor,
  IDENTITY_ROLES.reviewer,
  IDENTITY_ROLES.publisher,
  IDENTITY_ROLES.support,
];

export interface ScopedRoleAssignmentDto {
  readonly id: string;
  readonly roleCode: string;
  readonly roleName: string;
  readonly scopeType: string;
  readonly scopeId: string | null;
  readonly grantedAtUtc: string;
}

export const PLAN_CODES = {
  free: 'free',
  premium: 'premium',
  team: 'team',
} as const;

export type PlanCode = (typeof PLAN_CODES)[keyof typeof PLAN_CODES];

export const ENTITLEMENT_KEYS = {
  coursesAllLevels: 'courses.all_levels',
  practiceUnlimited: 'practice.unlimited',
  vocabTapTranslate: 'vocab.tap_translate',
  srsFlashcards: 'srs.flashcards',
  aiTranslator: 'ai.translator',
  aiTutor: 'ai.tutor',
  aiExerciseGenerator: 'ai.exercise_generator',
  aiRoleplay: 'ai.roleplay',
  aiWritingReview: 'ai.writing_review',
  aiPronunciation: 'ai.pronunciation',
  analyticsAdvanced: 'analytics.advanced',
  mobileOffline: 'mobile.offline',
  teamManage: 'team.manage',
} as const;

export type EntitlementKey = (typeof ENTITLEMENT_KEYS)[keyof typeof ENTITLEMENT_KEYS];

export interface AuthenticatedUserDto {
  readonly id: string;
  readonly email: string;
  readonly displayName: string;
  readonly roles: readonly string[];
  readonly uiLocale: string;
  readonly activeTargetLanguage: string;
  readonly onboardingCompleted: boolean;
  readonly planCode?: string;
  readonly entitlements?: Readonly<Record<string, boolean>>;
  readonly scopedRoles?: readonly ScopedRoleAssignmentDto[];
}

function resolveEntitlement(
  user: AuthenticatedUserDto | null,
  isAdmin: boolean,
  key: string,
): boolean {
  if (!user) {
    return false;
  }

  if (isAdmin) {
    return true;
  }

  if (user.entitlements && Object.prototype.hasOwnProperty.call(user.entitlements, key)) {
    return Boolean(user.entitlements[key]);
  }

  const normalizedPlan = (user.planCode ?? PLAN_CODES.free).toLowerCase();
  if (key === ENTITLEMENT_KEYS.teamManage) {
    return normalizedPlan === PLAN_CODES.team;
  }

  return normalizedPlan === PLAN_CODES.premium || normalizedPlan === PLAN_CODES.team;
}

export interface AuthSessionDto {
  readonly accessToken: string;
  readonly expiresAtUtc: string;
  readonly user: AuthenticatedUserDto;
  readonly mfaRequired?: boolean;
  readonly mfaChallengeToken?: string | null;
}

interface SessionState {
  readonly sessionGeneration: number;
  readonly accessToken: string | null;
  readonly user: AuthenticatedUserDto | null;
  readonly initialized: boolean;
  readonly isOfflineSession: boolean;
}

export function sanitizeLocalReturnUrl(raw: string | null | undefined, fallback: string): string {
  if (!raw) {
    return fallback;
  }

  const trimmed = raw.trim();
  if (!trimmed.startsWith('/') || trimmed.startsWith('//') || trimmed.includes('\\')) {
    return fallback;
  }

  if (trimmed.startsWith('/auth/login') || trimmed.startsWith('/auth/register')) {
    return fallback;
  }

  return trimmed;
}

export const SessionStore = signalStore(
  { providedIn: 'root' },
  withState<SessionState>({
    sessionGeneration: 0,
    accessToken: null,
    user: null,
    initialized: false,
    isOfflineSession: false,
  }),
  withComputed(({ accessToken, user, isOfflineSession, sessionGeneration }) => {
    // Refreshing credentials for the same learner must not restart progress/profile reads.
    const learningContext = computed(() => {
      const current = user();
      return current ? {
        userId: current.id, language: current.activeTargetLanguage, generation: sessionGeneration(),
        plan: current.planCode, offline: resolveEntitlement(current, isAdmin(), ENTITLEMENT_KEYS.mobileOffline),
      } : null;
    }, {
      equal: (a, b) => a?.userId === b?.userId && a?.language === b?.language && a?.generation === b?.generation &&
        a?.plan === b?.plan && a?.offline === b?.offline,
    });
    const isAdmin = computed(() =>
      Boolean(user()?.roles.some((r) => r.toLowerCase() === IDENTITY_ROLES.administrator.toLowerCase())),
    );
    const hasAnyRole = (allowed: readonly string[]) =>
      Boolean(
        user()?.roles.some((r) => allowed.some((a) => a.toLowerCase() === r.toLowerCase())),
      );
    const isStaff = computed(() => hasAnyRole(STAFF_ROLES));
    const canEditContent = computed(() =>
      hasAnyRole([IDENTITY_ROLES.administrator, IDENTITY_ROLES.editor, IDENTITY_ROLES.publisher]),
    );
    const canViewSupport = computed(() =>
      hasAnyRole([IDENTITY_ROLES.administrator, IDENTITY_ROLES.support]),
    );
    const planCode = computed<PlanCode>(() => {
      const raw = (user()?.planCode ?? PLAN_CODES.free).toLowerCase();
      if (raw === PLAN_CODES.premium) return PLAN_CODES.premium;
      if (raw === PLAN_CODES.team) return PLAN_CODES.team;
      return PLAN_CODES.free;
    });

    return {
      mode: computed(() => !user() ? 'guest' : isOfflineSession() ? 'offline' : 'online'),
      isAuthenticated: computed(() => Boolean(user() && (accessToken() || isOfflineSession()))),
      isAdmin,
      learningContext,
      isStaff,
      canEditContent,
      canViewSupport,
      isStudent: computed(() =>
        Boolean(user()?.roles.some((r) => r.toLowerCase() === IDENTITY_ROLES.student.toLowerCase())),
      ),
      planCode,
      isPremiumOrHigher: computed(
        () => isAdmin() || planCode() === PLAN_CODES.premium || planCode() === PLAN_CODES.team,
      ),
      hasOfflineAccess: computed(() =>
        resolveEntitlement(user(), isAdmin(), ENTITLEMENT_KEYS.mobileOffline),
      ),
      hasAnyAiEntitlement: computed(() => {
        const currentUser = user();
        const admin = isAdmin();
        return (
          resolveEntitlement(currentUser, admin, ENTITLEMENT_KEYS.aiTutor) ||
          resolveEntitlement(currentUser, admin, ENTITLEMENT_KEYS.aiRoleplay) ||
          resolveEntitlement(currentUser, admin, ENTITLEMENT_KEYS.aiTranslator) ||
          resolveEntitlement(currentUser, admin, ENTITLEMENT_KEYS.aiExerciseGenerator) ||
          resolveEntitlement(currentUser, admin, ENTITLEMENT_KEYS.aiWritingReview) ||
          resolveEntitlement(currentUser, admin, ENTITLEMENT_KEYS.aiPronunciation)
        );
      }),
      hasSrsFlashcards: computed(() =>
        resolveEntitlement(user(), isAdmin(), ENTITLEMENT_KEYS.srsFlashcards),
      ),
      hasPracticeUnlimited: computed(() =>
        resolveEntitlement(user(), isAdmin(), ENTITLEMENT_KEYS.practiceUnlimited),
      ),
      hasTapTranslate: computed(() =>
        resolveEntitlement(user(), isAdmin(), ENTITLEMENT_KEYS.vocabTapTranslate),
      ),
    };
  }),
  withMethods((store) => ({
    hasEntitlement(key: string): boolean {
      return resolveEntitlement(store.user(), store.isAdmin(), key);
    },
    setSession(session: AuthSessionDto, newLogin = false): void {
      patchState(store, {
        sessionGeneration: store.sessionGeneration() + Number(newLogin || store.user()?.id !== session.user.id),
        accessToken: session.accessToken,
        user: session.user,
        initialized: true,
        isOfflineSession: false,
      });
    },
    setOfflineSession(user: AuthenticatedUserDto): void {
      patchState(store, {
        sessionGeneration: store.sessionGeneration() + 1,
        accessToken: null,
        user,
        initialized: true,
        isOfflineSession: true,
      });
    },
    updateUser(user: AuthenticatedUserDto): void {
      if (user.id === store.user()?.id) patchState(store, { user });
    },
    patchUserUiLocale(uiLocale: string): void {
      const current = store.user();
      if (!current || current.uiLocale === uiLocale) {
        return;
      }
      patchState(store, { user: { ...current, uiLocale } });
    },
    clearSession(): void {
      patchState(store, {
        sessionGeneration: store.sessionGeneration() + 1,
        accessToken: null,
        user: null,
        initialized: true,
        isOfflineSession: false,
      });
    },
    markInitialized(): void {
      patchState(store, { initialized: true });
    },
  })),
);
