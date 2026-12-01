import { HttpClient } from '@angular/common/http';
import { computed, inject } from '@angular/core';
import { patchState, signalStore, withComputed, withMethods, withState } from '@ngrx/signals';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { API_ROUTES, DEFAULT_LOCALES } from '../constants/app.constants';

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

const FALLBACK_SPANISH: LanguageProfileDto = {
  code: DEFAULT_LOCALES.defaultTarget,
  defaultVariant: 'es-ES',
  nativeName: 'Español',
  displayNames: { uk: 'Іспанська', en: 'Spanish' },
  isEnabled: true,
  levelScale: 'CEFR',
  writingDirection: 'ltr',
  accentColor: '#F5A623',
  specialChars: ['ñ', 'á', 'é', 'í', 'ó', 'ú', 'ü', '¿', '¡'],
  ttsVoice: 'es-ES-ElviraNeural',
  sttLocale: 'es-ES',
  normalizationProfile: 'es-default',
};

interface LanguageRegistryState {
  readonly languages: readonly LanguageProfileDto[];
  readonly loaded: boolean;
  readonly loading: boolean;
}

export const LanguageRegistryStore = signalStore(
  { providedIn: 'root' },
  withState<LanguageRegistryState>({
    languages: [FALLBACK_SPANISH],
    loaded: false,
    loading: false,
  }),
  withComputed(({ languages }) => ({
    hasMultipleLanguages: computed(() => languages().length > 1),
    defaultLanguage: computed(() => languages()[0] ?? FALLBACK_SPANISH),
  })),
  withMethods((store) => {
    const http = inject(HttpClient);
    const apiBaseUrl = inject(API_BASE_URL);

    return {
      async ensureLoaded(): Promise<void> {
        if (store.loaded() || store.loading()) {
          return;
        }

        patchState(store, { loading: true });
        try {
          const url = buildApiUrl(apiBaseUrl, API_ROUTES.languages);
          const list = await firstValueFrom(http.get<LanguageProfileDto[]>(url));
          patchState(store, {
            languages: list.length > 0 ? list : [FALLBACK_SPANISH],
            loaded: true,
            loading: false,
          });
        } catch {
          patchState(store, { loading: false });
        }
      },
      findByCode(code: string): LanguageProfileDto {
        return (
          store.languages().find((l) => l.code.toLowerCase() === code.toLowerCase()) ??
          FALLBACK_SPANISH
        );
      },
      setLanguagesForTesting(languages: readonly LanguageProfileDto[]): void {
        patchState(store, { languages, loaded: true, loading: false });
      },
    };
  }),
);
