import { ApplicationRef, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { expect, it, vi } from 'vitest';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { ProfileApiService } from '../../core/profile/profile-api.service';
import { SessionStore } from '../../core/session/session.store';
import { injectCatalogGoals } from './catalog-goals';

it('loads goals once per learner and language, discarding late profile responses', async () => {
  const requests: Subject<{ activeLanguageProfile: { goals: string[] } }>[] = [];
  const getProfile = vi.fn(() => {
    const result = new Subject<{ activeLanguageProfile: { goals: string[] } }>();
    requests.push(result);
    return result;
  });
  const isOnline = signal(true);
  TestBed.configureTestingModule({ providers: [
    { provide: OfflineStorageService, useValue: { isOnline } },
    { provide: ProfileApiService, useValue: { getProfile } },
  ] });
  const store = TestBed.inject(SessionStore);
  const goals = TestBed.runInInjectionContext(() => injectCatalogGoals());
  const signIn = (id: string, language: string) => {
    store.setSession({
      accessToken: 'token', expiresAtUtc: '', user: {
        id, email: 'test@example.com', displayName: 'Student', roles: ['Student'],
        uiLocale: 'uk', activeTargetLanguage: language, onboardingCompleted: true,
      },
    });
    TestBed.tick();
  };

  signIn('student', 'es');
  signIn('student', 'es');
  signIn('student', 'en');
  expect(getProfile.mock.calls).toEqual([['es'], ['en']]);
  requests[1].next({ activeLanguageProfile: { goals: ['travel'] } });
  requests[0].next({ activeLanguageProfile: { goals: ['old'] } });
  await TestBed.inject(ApplicationRef).whenStable();
  expect(goals()).toEqual(['travel']);
  signIn('another', 'en');
  expect(goals()).toEqual([]);
  expect(getProfile).toHaveBeenCalledTimes(3);
  isOnline.set(false);
  TestBed.tick();
  requests[2].next({ activeLanguageProfile: { goals: ['old'] } });
  expect(goals()).toEqual([]);
});
