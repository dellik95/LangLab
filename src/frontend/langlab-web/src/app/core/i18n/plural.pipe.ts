import { inject, Pipe, PipeTransform } from '@angular/core';
import { I18nStore } from './i18n.store';

export type PluralNounKey = 'course' | 'exercise' | 'word' | 'lesson' | 'module';

type PluralCategory = 'one' | 'few' | 'many' | 'other';

interface PluralForms {
  readonly one: string;
  readonly few?: string;
  readonly many?: string;
  readonly other: string;
}

const UK_FORMS: Readonly<Record<PluralNounKey, PluralForms>> = {
  course: { one: 'курс', few: 'курси', many: 'курсів', other: 'курсів' },
  exercise: { one: 'вправа', few: 'вправи', many: 'вправ', other: 'вправ' },
  word: { one: 'слово', few: 'слова', many: 'слів', other: 'слів' },
  lesson: { one: 'урок', few: 'уроки', many: 'уроків', other: 'уроків' },
  module: { one: 'модуль', few: 'модулі', many: 'модулів', other: 'модулів' },
};

const EN_FORMS: Readonly<Record<PluralNounKey, PluralForms>> = {
  course: { one: 'course', other: 'courses' },
  exercise: { one: 'exercise', other: 'exercises' },
  word: { one: 'word', other: 'words' },
  lesson: { one: 'lesson', other: 'lessons' },
  module: { one: 'module', other: 'modules' },
};

const RULES_CACHE = new Map<string, Intl.PluralRules>();

function getPluralRules(locale: string): Intl.PluralRules {
  let rules = RULES_CACHE.get(locale);
  if (!rules) {
    rules = new Intl.PluralRules(locale);
    RULES_CACHE.set(locale, rules);
  }
  return rules;
}

export function pluralizeNoun(count: number, noun: PluralNounKey, locale: string): string {
  const safeCount = Number.isFinite(count) ? Math.abs(count) : 0;
  const isEn = locale.toLowerCase().startsWith('en');
  const forms = isEn ? EN_FORMS[noun] : UK_FORMS[noun];
  const category = getPluralRules(isEn ? 'en' : 'uk').select(safeCount) as PluralCategory;
  return forms[category] ?? forms.other;
}

@Pipe({
  name: 'plural',
  pure: false,
})
export class PluralPipe implements PipeTransform {
  private readonly i18n = inject(I18nStore);

  transform(count: number | null | undefined, noun: PluralNounKey): string {
    const safe = count ?? 0;
    return `${safe} ${pluralizeNoun(safe, noun, this.i18n.locale())}`;
  }
}
