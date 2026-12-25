import { httpResource } from '@angular/common/http';
import { computed, effect, inject, linkedSignal } from '@angular/core';
import { signalStore, withComputed, withHooks, withMethods, withProps } from '@ngrx/signals';
import { fromEvent } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import type { GeneratorExerciseType, TutorMode, WritingType } from '../ai/ai.models';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/api-routes';
import { I18nStore } from '../i18n/i18n.store';

export interface LanguageProfileDto {
  readonly code: string;
  readonly defaultVariant: string;
  readonly nativeName: string;
  readonly displayNames: Readonly<Record<string, string>>;
  readonly isEnabled: boolean;
  readonly levelScale: string;
  readonly writingDirection: 'ltr' | 'rtl';
  readonly accentColor: string;
  readonly specialChars: readonly string[];
  readonly ttsVoice: string;
  readonly sttLocale: string;
  readonly normalizationProfile: string;
}

export interface LearningOptions {
  readonly languages: readonly LanguageProfileDto[];
  readonly programs: readonly string[];
  readonly levels: readonly string[];
  readonly levelScale: string;
  readonly defaultAiLevel: string;
  readonly tutorModes: readonly TutorMode[];
  readonly writingTypes: readonly WritingType[];
  readonly exerciseTypes: readonly GeneratorExerciseType[];
  readonly exerciseMinCount: number;
  readonly exerciseMaxCount: number;
  readonly defaultExerciseCount: number;
  readonly goals: readonly string[];
  readonly interests: readonly string[];
  readonly dailyGoalPoints: readonly number[];
  readonly defaultDailyGoalPoints: number;
  readonly instructionLocales: readonly string[];
}

const OPTIONS_KEY = 'langlab.learningOptions.v2';

function isStringList(value: unknown): value is string[] {
  return Array.isArray(value) && value.every(item => typeof item === 'string' && item.trim().length > 0);
}

function parseOptions(value: unknown): LearningOptions {
  const options = value as LearningOptions;
  if (!Array.isArray(options?.languages) || !options.languages.every(l =>
        typeof l?.code === 'string' && l.code.length > 0 && isStringList(l.specialChars)) ||
      !isStringList(options.levels) || !options.levels.includes(options.defaultAiLevel) ||
      !isStringList(options.tutorModes) || !options.tutorModes.length ||
      !isStringList(options.writingTypes) || !options.writingTypes.length ||
      !isStringList(options.exerciseTypes) || !options.exerciseTypes.length ||
      !Number.isSafeInteger(options.exerciseMinCount) || options.exerciseMinCount < 1 ||
      !Number.isSafeInteger(options.exerciseMaxCount) || !Number.isSafeInteger(options.defaultExerciseCount) ||
      options.defaultExerciseCount < options.exerciseMinCount || options.defaultExerciseCount > options.exerciseMaxCount ||
      !isStringList(options.programs) || !isStringList(options.goals) || !isStringList(options.interests) ||
      !Array.isArray(options.dailyGoalPoints) || !options.dailyGoalPoints.every(n => Number.isInteger(n) && n > 0) ||
      !options.dailyGoalPoints.includes(options.defaultDailyGoalPoints) ||
      !isStringList(options.instructionLocales) || !options.levelScale) {
    throw new Error('Invalid learning options');
  }
  return options;
}

export function optionSelection<T extends string>(choices: () => readonly T[]) {
  return linkedSignal<readonly T[], T | undefined>({
    source: choices,
    computation: (items, previous) => items.find(item => item === previous?.value) ?? items[0],
  });
}

function readLastOptions(): LearningOptions | undefined {
  try {
    const saved = localStorage.getItem(OPTIONS_KEY);
    return saved ? parseOptions(JSON.parse(saved)) : undefined;
  } catch {
    return undefined;
  }
}

// Only public reference data is persisted. Account preferences and entitlements stay session-scoped.
export const LanguageRegistryStore = signalStore(
  { providedIn: 'root' },
  withProps(() => {
    const url = buildApiUrl(inject(API_BASE_URL), API_ROUTES.learningOptions);
    const _options = httpResource<LearningOptions>(() => url, { parse: parseOptions });
    const cached = readLastOptions();
    const data = linkedSignal<LearningOptions | undefined, LearningOptions | undefined>({
      source: () => _options.hasValue() ? _options.value() : undefined,
      computation: (next, previous) => next ?? previous?.value ?? cached,
    }).asReadonly();
    return { _options, data };
  }),
  withComputed(({ data, _options }) => {
    const languages = computed(() => data()?.languages.filter(language => language.isEnabled) ?? []);
    const levels = computed(() => data()?.levels ?? []);
    return {
      languages,
      levels,
      languageOptions: computed(() => languages().map(language => ({
        value: language.code, label: language.nativeName + ' (' + language.code + ')',
      }))),
      levelOptions: computed(() => levels().map(value => ({ value, label: value }))),
      tutorModes: computed(() => data()?.tutorModes ?? []),
      writingTypes: computed(() => data()?.writingTypes ?? []),
      exerciseTypes: computed(() => data()?.exerciseTypes ?? []),
      exerciseCounts: computed(() => {
        const options = data();
        if (!options) return [];
        const { exerciseMinCount, exerciseMaxCount } = options;
        return Array.from({ length: exerciseMaxCount - exerciseMinCount + 1 }, (_, index) => exerciseMinCount + index);
      }),
      programs: computed(() => data()?.programs ?? []),
      goals: computed(() => data()?.goals ?? []),
      interests: computed(() => data()?.interests ?? []),
      dailyGoalPoints: computed(() => data()?.dailyGoalPoints ?? []),
      instructionLocales: computed(() => data()?.instructionLocales ?? []),
      hasMultipleLanguages: computed(() => languages().length > 1),
      defaultLanguage: computed(() => languages()[0]),
      loading: _options.isLoading,
      failed: computed(() => !!_options.error() && !data()),
    };
  }),
  withMethods(store => ({
    reload: () => store._options.reload(),
    dailyGoalPointsSelection() {
      return linkedSignal<LearningOptions | undefined, number>({
        source: store.data,
        computation: (options, previous) => previous && options?.dailyGoalPoints.includes(previous.value)
          ? previous.value : options?.defaultDailyGoalPoints ?? 0,
      });
    },
    languageSelection() {
      return linkedSignal<readonly LanguageProfileDto[], string>({
        source: store.languages,
        computation: (languages, previous) => {
          const selected = languages.find(language => language.code === previous?.value);
          return selected?.code ?? languages[0]?.code ?? '';
        },
      });
    },
    levelSelection(useAiDefault = false) {
      return linkedSignal<LearningOptions | undefined, string>({
        source: store.data,
        computation: (options, previous) => {
          if (!options) return '';
          const preferred = previous?.value || (useAiDefault ? options.defaultAiLevel : '');
          return options.levels.includes(preferred) ? preferred : options.levels[0] ?? '';
        },
      });
    },
    findByCode(code: string) {
      return store.languages().find(l => l.code.toLowerCase() === code.toLowerCase()) ??
        { code, writingDirection: 'ltr' as const, specialChars: [] as readonly string[] };
    },
  })),
  withHooks({
    onInit(store) {
      const i18n = inject(I18nStore);
      let lastLocale = i18n.locale();
      effect(() => {
        const locale = i18n.locale();
        if (locale !== lastLocale) {
          lastLocale = locale;
          store.reload();
        }
      });
      effect(() => {
        if (!store._options.hasValue()) return;
        try { localStorage.setItem(OPTIONS_KEY, JSON.stringify(store._options.value())); }
        catch { /* Optional public snapshot. Online controls still use the resource. */ }
      });
      if (typeof window !== 'undefined') {
        fromEvent(window, 'online').pipe(takeUntilDestroyed()).subscribe(() => store.reload());
      }
    },
  }),
);
