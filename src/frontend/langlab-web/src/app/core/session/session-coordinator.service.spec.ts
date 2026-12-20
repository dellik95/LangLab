import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { firstValueFrom, of, Subject } from 'rxjs';
import { expect, it, vi } from 'vitest';
import { AuthApiService } from '../auth/auth-api.service';
import { I18nStore } from '../i18n/i18n.store';
import { OfflineSessionCache } from '../offline/offline-session-cache';
import { ProfileApiService, UserProfileDto } from '../profile/profile-api.service';
import { SessionInvalidation } from './session-invalidation';
import { SessionCoordinator } from './session-coordinator.service';
import { SessionProfile } from './session-profile';
import { AuthSessionDto, SessionStore } from './session.store';

function login(id = 'alice', uiLocale = 'uk'): AuthSessionDto {
  return { accessToken: 'token-' + id, expiresAtUtc: '', user: {
    id, uiLocale, email: 'test@example.com', displayName: id, roles: ['Student'], activeTargetLanguage: 'es',
    onboardingCompleted: true, planCode: 'pro', entitlements: { 'mobile.offline': true },
  } };
}

function setup() {
  const writes: Subject<{ uiLocale: string; profileVersion: number }>[] = [];
  const auth = { refresh: vi.fn(() => refresh), getMe: vi.fn(() => of({ ...login().user, planCode: 'free', entitlements: {} })) };
  const refresh = new Subject<AuthSessionDto>();
  const response = new Subject<UserProfileDto>();
  const patch = new Subject<UserProfileDto>();
  const api = {
    updateUiLocale: vi.fn(() => {
      const result = new Subject<{ uiLocale: string; profileVersion: number }>();
      writes.push(result);
      return result;
    }),
    getProfile: () => response, patchProfile: () => patch,
  };
  const offline = {
    clearAllPrivateData: vi.fn().mockResolvedValue(undefined), saveOfflineSessionSnapshot: vi.fn(),
    readOfflineSessionSnapshot: vi.fn(),
  };
  const reset = vi.fn();
  TestBed.configureTestingModule({ providers: [
    provideHttpClient(), provideRouter([]), { provide: AuthApiService, useValue: auth },
    { provide: ProfileApiService, useValue: api }, { provide: OfflineSessionCache, useValue: offline },
    { provide: SessionInvalidation, useValue: { progress: { next: reset } } },
  ] });
  const session = TestBed.inject(SessionStore);
  const coordinator = TestBed.inject(SessionCoordinator);
  const profile = TestBed.inject(SessionProfile);
  const i18n = TestBed.inject(I18nStore);
  return { session, coordinator, profile, i18n, api, writes, response, patch, offline, refresh, reset };
}

it('serializes locale changes across refresh and restores the last confirmed language on error', async () => {
  const { coordinator, refresh, session, profile, i18n, writes } = setup();
  coordinator.establishOnlineSession(login());
  const pending = firstValueFrom(coordinator.refreshSingleFlight());
  const en = profile.changeUiLocale('en');
  const uk = profile.changeUiLocale('uk');
  expect(writes).toHaveLength(1);
  writes[0].next({ uiLocale: 'en', profileVersion: 2 });
  await en;
  await Promise.resolve();
  expect(i18n.locale()).toBe('uk');
  expect(writes).toHaveLength(2);
  writes[1].error(new Error('unavailable'));
  await uk;
  refresh.next(login());
  await pending;
  expect(session.user()?.uiLocale).toBe('en');
  expect(i18n.locale()).toBe('en');
  expect(profile.failedLocale()).toBe('uk');
});

it('discards late reads, profile saves and queued locale writes after account changes', async () => {
  const { session, coordinator, profile, response, patch, writes, offline, reset } = setup();
  coordinator.establishOnlineSession(login());
  const read = profile.read();
  const saved = profile.save({ expectedVersion: 1, uiLocale: 'en' });
  const queued = profile.changeUiLocale('en');
  coordinator.establishOnlineSession(login('bob'));
  response.next({ userId: 'alice' } as UserProfileDto);
  patch.next({ userId: 'alice', displayName: 'Old', uiLocale: 'en' } as UserProfileDto);
  expect(await read).toBeNull();
  expect(await saved).toBeNull();
  await queued;
  expect(writes).toHaveLength(0);
  expect(session.user()).toEqual(login('bob').user);
  expect(reset).toHaveBeenCalledOnce();
  expect(offline.clearAllPrivateData).toHaveBeenCalledOnce();
});

it('drops offline access on downgrade and clears progress when ending the session', async () => {
  const { coordinator, session, reset, offline } = setup();
  coordinator.establishOnlineSession(login());
  await coordinator.reloadAccess();
  expect(session.hasOfflineAccess()).toBe(false);
  expect(offline.clearAllPrivateData).toHaveBeenCalledOnce();
  await coordinator.clearSession();
  expect(session.mode()).toBe('guest');
  expect(reset).toHaveBeenCalledTimes(2);
});

it('keeps guest choices local and restores the offline owner’s language without sending writes', async () => {
  const { session, coordinator, profile, i18n, offline, api } = setup();
  await profile.changeUiLocale('uk');
  offline.readOfflineSessionSnapshot.mockResolvedValue({ user: login('alice', 'en').user });
  const online = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
  try {
    expect(await coordinator.tryRestoreSession()).toBe(true);
    expect(session.mode()).toBe('offline');
    expect(i18n.locale()).toBe('en');
    expect(api.updateUiLocale).not.toHaveBeenCalled();
  } finally { online.mockRestore(); }
});

it('rotates the token without undoing a downgrade confirmed during the refresh', async () => {
  const { coordinator, refresh, session } = setup();
  coordinator.establishOnlineSession(login());
  const pending = firstValueFrom(coordinator.refreshSingleFlight());
  await coordinator.reloadAccess();
  refresh.next({ ...login(), accessToken: 'rotated' });
  await pending;
  expect(session.accessToken()).toBe('rotated');
  expect(session.user()?.planCode).toBe('free');
  expect(session.hasOfflineAccess()).toBe(false);
});
