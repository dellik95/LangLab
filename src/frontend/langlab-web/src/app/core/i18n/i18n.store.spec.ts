import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AuthApiService } from '../auth/auth-api.service';
import { DEFAULT_LOCALES, STORAGE_KEYS } from '../constants/app.constants';
import { OfflineStorageService } from '../offline/offline-storage.service';
import { ProfileApiService } from '../profile/profile-api.service';
import { SessionCoordinator } from '../session/session-coordinator.service';
import { SessionStore } from '../session/session.store';
import { I18nStore } from './i18n.store';

describe('I18nStore', () => {
  afterEach(() => {
    localStorage.removeItem(STORAGE_KEYS.uiLocale);
  });

  beforeEach(() => {
    localStorage.removeItem(STORAGE_KEYS.uiLocale);
    TestBed.configureTestingModule({});
  });

  it('defaults to Ukrainian and switches to English updating document lang', () => {
    const store = TestBed.inject(I18nStore);
    const doc = TestBed.inject(DOCUMENT);

    expect(store.locale()).toBe(DEFAULT_LOCALES.uk);
    expect(store.translate('nav.courses')).toBe('Курси');

    store.setLocale(DEFAULT_LOCALES.en);
    TestBed.tick();

    expect(store.locale()).toBe(DEFAULT_LOCALES.en);
    expect(store.translate('nav.courses')).toBe('Courses');
    expect(doc.documentElement.lang).toBe(DEFAULT_LOCALES.en);
    expect(localStorage.getItem(STORAGE_KEYS.uiLocale)).toBe(DEFAULT_LOCALES.en);
  });

  it('interpolates parameters cleanly', () => {
    const store = TestBed.inject(I18nStore);
    store.setLocale(DEFAULT_LOCALES.en);
    expect(store.translate('onboarding.stepCounter', { step: 2 })).toBe('Step 2 of 4');
  });

  it('persists UI locale change immediately for authenticated users via SessionCoordinator', () => {
    const persistedLocales: string[] = [];
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthApiService, useValue: {} },
        {
          provide: ProfileApiService,
          useValue: {
            updateUiLocale: (loc: string) => {
              persistedLocales.push(loc);
              return of({ uiLocale: loc, profileVersion: 2 });
            },
          },
        },
        {
          provide: OfflineStorageService,
          useValue: {
            saveOfflineSessionSnapshot: async () => {},
            hydrateIndex: async () => {},
            clearAllPrivateData: async () => {},
          },
        },
      ],
    });

    const sessionStore = TestBed.inject(SessionStore);
    const i18n = TestBed.inject(I18nStore);
    const coordinator = TestBed.inject(SessionCoordinator);

    coordinator.establishOnlineSession({
      accessToken: 'jwt-token',
      expiresAtUtc: '2099-01-01T00:00:00Z',
      user: {
        id: 'u-1',
        email: 'user@langlab.app',
        displayName: 'User',
        roles: ['Student'],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
      },
    });
    expect(i18n.locale()).toBe(DEFAULT_LOCALES.uk);

    coordinator.changeUiLocale(DEFAULT_LOCALES.en);

    expect(i18n.locale()).toBe(DEFAULT_LOCALES.en);
    expect(sessionStore.user()?.uiLocale).toBe(DEFAULT_LOCALES.en);
    expect(persistedLocales).toEqual(['en']);
  });
});
