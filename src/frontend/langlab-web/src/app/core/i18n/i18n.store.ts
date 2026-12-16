import { DEFAULT_LOCALES, STORAGE_KEYS } from '../constants/app.constants';
import { DOCUMENT } from '@angular/common';
import { computed, effect, inject } from '@angular/core';
import { patchState, signalStore, withComputed, withHooks, withMethods, withState } from '@ngrx/signals';
import { TRANSLATION_CATALOG, TranslationTree } from './translation-catalog';

export type UiLocale = typeof DEFAULT_LOCALES.uk | typeof DEFAULT_LOCALES.en;

export function isUiLocale(code: string): code is UiLocale {
  return code === DEFAULT_LOCALES.uk || code === DEFAULT_LOCALES.en;
}

interface I18nState {
  readonly locale: UiLocale;
  readonly requestedLocale: UiLocale;
  readonly dictionary: TranslationTree | null;
  readonly loadFailure: UiLocale | null;
}

function readInitialLocale(): UiLocale {
  const location = inject(DOCUMENT).location;
  if (location && !/^\/(app|admin)(?:\/|$)/.test(location.pathname)) {
    const locale = new URLSearchParams(location.search).get('lang');
    if (locale && isUiLocale(locale)) return locale;
  }
  try {
    const saved = globalThis.localStorage?.getItem(STORAGE_KEYS.uiLocale);
    if (saved && isUiLocale(saved)) return saved;
  } catch { /* Storage can be disabled. */ }
  return DEFAULT_LOCALES.defaultUi;
}

const indexes = new WeakMap<TranslationTree, ReadonlyMap<string, string>>();

function resolveKey(tree: TranslationTree | null, key: string): string | null {
  if (!tree) return null;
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
  withState<I18nState>(() => {
    const locale = readInitialLocale();
    return { locale, requestedLocale: locale, dictionary: inject(TRANSLATION_CATALOG).get(locale) ?? null, loadFailure: null };
  }),
  withComputed(({ locale }) => ({
    intlLocale: computed(() => (locale() === DEFAULT_LOCALES.uk ? 'uk-UA' : 'en-GB')),
  })),
  withMethods((store, catalog = inject(TRANSLATION_CATALOG)) => {
    let revision = 0;
    let active: Promise<boolean> | undefined;
    function setLocale(locale: UiLocale): Promise<boolean> {
      const current = ++revision;
      patchState(store, { requestedLocale: locale, loadFailure: null });
      const commit = (language: UiLocale, dictionary: TranslationTree) => {
        if (current !== revision) return false;
        patchState(store, { locale: language, requestedLocale: language, dictionary,
          loadFailure: language === locale ? null : locale });
        try { globalThis.localStorage?.setItem(STORAGE_KEYS.uiLocale, language); } catch { /* Private browsing. */ }
        return language === locale;
      };
      const cached = catalog.get(locale);
      if (cached) return active = Promise.resolve(commit(locale, cached));
      return active = catalog.load(locale).then(data => commit(locale, data)).catch(async () => {
        if (current !== revision) return false;
        if (!store.dictionary()) {
          const fallback = locale === 'uk' ? 'en' : 'uk';
          try { return commit(fallback, await catalog.load(fallback)); } catch { /* Show the startup retry. */ }
        }
        if (current === revision) patchState(store, { requestedLocale: store.locale(), loadFailure: locale });
        return false;
      });
    }
    return {
      setLocale,
      async ready(): Promise<void> {
        if (!active && !store.dictionary()) setLocale(store.requestedLocale());
        while (active) {
          const request = active;
          await request;
          if (request === active) return;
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
    };
  }),
  withHooks({
    onInit(store) {
      const documentRef = inject(DOCUMENT);
      effect(() => {
        documentRef.documentElement.lang = store.locale();
      });
    },
  }),
);
