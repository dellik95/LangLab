import { computed } from '@angular/core';
import { patchState, signalStore, withComputed, withMethods, withState } from '@ngrx/signals';

export const IDENTITY_ROLES = {
  student: 'Student',
  administrator: 'Administrator',
} as const;

export interface AuthenticatedUserDto {
  readonly id: string;
  readonly email: string;
  readonly displayName: string;
  readonly roles: readonly string[];
  readonly uiLocale: string;
  readonly activeTargetLanguage: string;
  readonly onboardingCompleted: boolean;
}

export interface AuthSessionDto {
  readonly accessToken: string;
  readonly expiresAtUtc: string;
  readonly user: AuthenticatedUserDto;
}

interface SessionState {
  readonly accessToken: string | null;
  readonly user: AuthenticatedUserDto | null;
  readonly initialized: boolean;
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
    accessToken: null,
    user: null,
    initialized: false,
  }),
  withComputed(({ accessToken, user }) => ({
    isAuthenticated: computed(() => Boolean(accessToken() && user())),
    isAdmin: computed(() =>
      Boolean(user()?.roles.some((r) => r.toLowerCase() === IDENTITY_ROLES.administrator.toLowerCase())),
    ),
    isStudent: computed(() =>
      Boolean(user()?.roles.some((r) => r.toLowerCase() === IDENTITY_ROLES.student.toLowerCase())),
    ),
  })),
  withMethods((store) => ({
    setSession(session: AuthSessionDto): void {
      patchState(store, {
        accessToken: session.accessToken,
        user: session.user,
        initialized: true,
      });
    },
    updateUser(user: AuthenticatedUserDto): void {
      patchState(store, { user });
    },
    clearSession(): void {
      patchState(store, {
        accessToken: null,
        user: null,
        initialized: true,
      });
    },
    markInitialized(): void {
      patchState(store, { initialized: true });
    },
  })),
);
