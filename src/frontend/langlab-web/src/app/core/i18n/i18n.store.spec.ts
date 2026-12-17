import { TRANSLATION_CATALOG, TranslationCatalog, TranslationTree } from './translation-catalog';
import { SessionProfile } from '../session/session-profile';
import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AuthApiService } from '../auth/auth-api.service';
import { DEFAULT_LOCALES, STORAGE_KEYS } from '../constants/app.constants';
import { OfflineSessionCache } from '../offline/offline-session-cache';
import { ProfileApiService } from '../profile/profile-api.service';
import { SessionCoordinator } from '../session/session-coordinator.service';
import { SessionStore } from '../session/session.store';
import { I18nStore } from './i18n.store';

describe('I18nStore', () => {
  beforeEach(() => {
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

  it('persists UI locale change immediately for authenticated users via SessionProfile', () => {
    const persistedLocales: string[] = [];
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
          provide: OfflineSessionCache,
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

    TestBed.inject(SessionProfile).changeUiLocale(DEFAULT_LOCALES.en);

    expect(i18n.locale()).toBe(DEFAULT_LOCALES.en);
    expect(sessionStore.user()?.uiLocale).toBe(DEFAULT_LOCALES.en);
    expect(persistedLocales).toEqual(['en']);
  });
});

it('coalesces cold dictionary reads and ignores an obsolete response after switching back', async () => {
  const uk = { nav: { courses: 'Курси' } };
  let reply!: (tree: TranslationTree) => void;
  const fetchLocale = vi.fn(() => new Promise<TranslationTree>(resolve => { reply = resolve; }));
  const catalog = new TranslationCatalog(new Map([['uk', uk]]), fetchLocale);
  TestBed.overrideProvider(TRANSLATION_CATALOG, { useValue: catalog });
  const i18n = TestBed.inject(I18nStore);
  const old = i18n.setLocale('en');
  const pending = i18n.setLocale('en');
  expect(fetchLocale).toHaveBeenCalledOnce();
  expect(i18n.translate('nav.courses')).toBe('Курси');
  await i18n.setLocale('uk');
  reply({ nav: { courses: 'Courses' } });
  await Promise.all([old, pending, i18n.ready()]);
  expect(i18n.locale()).toBe('uk');
  expect(i18n.translate('nav.courses')).toBe('Курси');
  await i18n.setLocale('en');
  expect(i18n.translate('nav.courses')).toBe('Courses');
  expect(fetchLocale).toHaveBeenCalledOnce();
});

it('falls back on cold start and retries a failed locale without mixing the dictionary and formats', async () => {
  localStorage.setItem(STORAGE_KEYS.uiLocale, 'en');
  const fetchLocale = vi.fn().mockRejectedValueOnce(new Error('offline'))
    .mockResolvedValueOnce({ nav: { courses: 'Курси' } }).mockResolvedValueOnce({ nav: { courses: 'Courses' } });
  TestBed.overrideProvider(TRANSLATION_CATALOG, { useValue: new TranslationCatalog(new Map(), fetchLocale) });
  const i18n = TestBed.inject(I18nStore);
  await i18n.ready();
  expect(i18n.intlLocale()).toBe('uk-UA');
  expect(i18n.loadFailure()).toBe('en');
  await i18n.setLocale('en');
  expect(i18n.translate('nav.courses')).toBe('Courses');
  expect(i18n.intlLocale()).toBe('en-GB');
  expect(i18n.loadFailure()).toBeNull();
});
