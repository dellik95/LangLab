import { registerLocaleData } from '@angular/common';
import uk from '@angular/common/locales/uk';
import enGB from '@angular/common/locales/en-GB';
import { DOCUMENT } from '@angular/common';
import { computed, effect, inject } from '@angular/core';
import { patchState, signalStore, withComputed, withHooks, withMethods, withState } from '@ngrx/signals';
import enTranslations from '../../../../public/i18n/en.json';
import ukTranslations from '../../../../public/i18n/uk.json';
import { DEFAULT_LOCALES, STORAGE_KEYS } from '../constants/app.constants';

registerLocaleData(uk);
registerLocaleData(enGB);

export type UiLocale = typeof DEFAULT_LOCALES.uk | typeof DEFAULT_LOCALES.en;

type TranslationTree = { readonly [key: string]: string | TranslationTree };

const DICTIONARIES: Readonly<Record<UiLocale, TranslationTree>> = {
  uk: ukTranslations as TranslationTree,
  en: enTranslations as TranslationTree,
};

export function isUiLocale(code: string): code is UiLocale {
  return Object.hasOwn(DICTIONARIES, code);
}

interface I18nState {
  readonly locale: UiLocale;
}

function readInitialLocale(): UiLocale {
  if (typeof globalThis.localStorage === 'undefined') {
    return DEFAULT_LOCALES.defaultUi;
  }

  const saved = globalThis.localStorage.getItem(STORAGE_KEYS.uiLocale);
  return saved === DEFAULT_LOCALES.en ? DEFAULT_LOCALES.en : DEFAULT_LOCALES.uk;
}

// Dictionaries are bundled synchronously. Index leaf values once per language for frequent template reads.
const indexes = new WeakMap<TranslationTree, ReadonlyMap<string, string>>();

function resolveKey(tree: TranslationTree, key: string): string | null {
  let index = indexes.get(tree);
  if (!index) {
    const entries = new Map<string, string>();
    const visit = (branch: TranslationTree, prefix: string) => {
      for (const [part, value] of Object.entries(branch)) {
        const path = prefix + part;
        if (typeof value === 'string') entries.set(path, value);
        else visit(value, path + '.');
      }
    };
    visit(tree, '');
    index = entries;
    indexes.set(tree, index);
  }
  return index.get(key) ?? null;
}

function interpolate(template: string, params?: Readonly<Record<string, string | number>>): string {
  if (!params) {
    return template;
  }

  return template.replace(/\{\{\s*(\w+)\s*\}\}/g, (_, token: string) =>
    Object.hasOwn(params, token) ? String(params[token]) : `{{${token}}}`,
  );
}

export const I18nStore = signalStore(
  { providedIn: 'root' },
  withState<I18nState>(() => ({
    locale: readInitialLocale(),
  })),
  withComputed(({ locale }) => ({
    dictionary: computed(() => DICTIONARIES[locale()]),
    intlLocale: computed(() => (locale() === DEFAULT_LOCALES.uk ? 'uk-UA' : 'en-GB')),
  })),
  withMethods((store) => ({
    setLocale(locale: UiLocale): void {
      patchState(store, { locale });
      if (typeof globalThis.localStorage !== 'undefined') {
        globalThis.localStorage.setItem(STORAGE_KEYS.uiLocale, locale);
      }
    },
    has(key: string): boolean {
      return resolveKey(store.dictionary(), key) !== null;
    },
    translate(key: string, params?: Readonly<Record<string, string | number>>): string {
      const value = resolveKey(store.dictionary(), key);
      return value !== null ? interpolate(value, params) : key;
    },
    levelDescription(code: string): string {
      return resolveKey(store.dictionary(), 'landing.level' + code) ?? '';
    },
    formatDate(value: string | Date, options?: Intl.DateTimeFormatOptions): string {
      const date = typeof value === 'string' ? new Date(value) : value;
      return new Intl.DateTimeFormat(store.intlLocale(), options ?? { dateStyle: 'medium' }).format(date);
    },
    formatNumber(value: number, options?: Intl.NumberFormatOptions): string {
      return new Intl.NumberFormat(store.intlLocale(), options).format(value);
    },
  })),
  withHooks({
    onInit(store) {
      const documentRef = inject(DOCUMENT);
      effect(() => {
        documentRef.documentElement.lang = store.locale();
      });
    },
  }),
);
