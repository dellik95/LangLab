import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { DEFAULT_LOCALES, STORAGE_KEYS } from '../constants/app.constants';
import { I18nStore } from './i18n.store';

describe('I18nStore', () => {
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
});
