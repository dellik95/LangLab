import { cacheOfflineAssets } from '../offline/offline-assets';
import { registerLocaleData } from '@angular/common';
import { InjectionToken } from '@angular/core';
import type { UiLocale } from './i18n.store';

export type TranslationTree = { readonly [key: string]: string | TranslationTree };

async function readDictionary(locale: UiLocale): Promise<TranslationTree> {
  const [response, data] = await Promise.all([
    fetch('/i18n/' + locale + '.json', { credentials: 'omit', cache: 'no-cache' }),
    locale === 'uk' ? import('@angular/common/locales/uk') : import('@angular/common/locales/en-GB'),
  ]);
  if (!response.ok) throw new Error('Dictionary unavailable');
  const dictionary = await response.json();
  if (typeof dictionary?.common?.retry !== 'string' || typeof dictionary?.nav?.courses !== 'string') {
    throw new Error('Invalid translation dictionary');
  }
  registerLocaleData(data.default);
  cacheOfflineAssets(locale);
  return dictionary;
}

export class TranslationCatalog {
  private readonly pending = new Map<UiLocale, Promise<TranslationTree>>();
  constructor(
    private readonly cache = new Map<UiLocale, TranslationTree>(),
    private readonly read = readDictionary,
  ) {}

  get(locale: UiLocale) { return this.cache.get(locale); }

  load(locale: UiLocale): Promise<TranslationTree> {
    const current = this.get(locale);
    if (current) return Promise.resolve(current);
    const existing = this.pending.get(locale);
    if (existing) return existing;
    const request = this.read(locale).then(dictionary => {
      this.cache.set(locale, dictionary);
      return dictionary;
    }).finally(() => this.pending.delete(locale));
    this.pending.set(locale, request);
    return request;
  }
}

export const TRANSLATION_CATALOG = new InjectionToken<TranslationCatalog>('Translation catalog', {
  providedIn: 'root', factory: () => new TranslationCatalog(),
});
