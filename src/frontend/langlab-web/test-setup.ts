import { registerLocaleData } from '@angular/common';
import ukLocale from '@angular/common/locales/uk';
import enGB from '@angular/common/locales/en-GB';
import { TestBed } from '@angular/core/testing';
import en from './public/i18n/en.json';
import uk from './public/i18n/uk.json';
import { TRANSLATION_CATALOG, TranslationCatalog, TranslationTree } from './src/app/core/i18n/translation-catalog';
import { STORAGE_KEYS } from './src/app/core/constants/app.constants';

registerLocaleData(ukLocale);
registerLocaleData(enGB);

// Vitest may reuse the same browser environment across specs in a worker.
beforeEach(() => {
  TestBed.configureTestingModule({ providers: [{
    provide: TRANSLATION_CATALOG,
    useValue: new TranslationCatalog(new Map<'uk' | 'en', TranslationTree>([['uk', uk], ['en', en]])),
  }] });
  localStorage.removeItem(STORAGE_KEYS.uiLocale);
  document.documentElement.removeAttribute('lang');
});
