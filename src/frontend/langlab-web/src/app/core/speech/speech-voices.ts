import { HttpClient } from '@angular/common/http';
import { computed, DestroyRef, inject, Service, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { SessionStore } from '../session/session.store';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/api-routes';
import { STORAGE_KEYS } from '../constants/app.constants';

export type SpeechSpeed = 0.75 | 1;

export interface SpeechVoiceOption {
  readonly id: string;
  readonly label: string;
  readonly language: string;
}

interface SpeechVoicesApiResponse {
  readonly enabled: boolean;
  readonly provider: string;
  readonly defaultVoice: string;
  readonly voices: readonly SpeechVoiceOption[];
}

@Service()
export class SpeechVoices {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly session = inject(SessionStore);
  private readonly voiceLanguage = signal('');
  private voiceRevision = 0;
  private loadedKey?: string;
  readonly neuralEnabled = signal(false);
  readonly serverVoices = signal<readonly SpeechVoiceOption[]>([]);
  private readonly browserVoices = signal<readonly SpeechSynthesisVoice[]>([]);
  private readonly matchingVoices = computed(() => {
    const language = this.voiceLanguage().split('-')[0];
    return this.browserVoices().filter(v => v.lang.toLowerCase().split('-')[0] === language);
  });
  readonly selectedVoiceId = signal<string>(this.readStoredVoice());
  readonly voices = computed<readonly SpeechVoiceOption[]>(() => {
    if (this.neuralEnabled() && this.serverVoices().length > 0) {
      return this.serverVoices();
    }
    return this.matchingVoices().map((v) => ({
      id: v.voiceURI,
      label: v.name,
      language: v.lang,
    }));
  });

  readonly supported = computed(
    () =>
      this.neuralEnabled() ||
      (typeof window !== 'undefined' && 'speechSynthesis' in window),
  );

  constructor() {
    this.initBrowserVoices();
  }

  async ensureInitialized(language = this.session.learningContext()?.language ?? ''): Promise<void> {
    const code = language.trim().toLowerCase().split('-')[0];
    const cacheKey = `${code}|${this.session.sessionGeneration()}|${this.session.hasNeuralTts()}`;
    if (this.loadedKey === cacheKey) return;
    const revision = ++this.voiceRevision;
    this.voiceLanguage.set(code);
    this.loadedKey = undefined;
    this.neuralEnabled.set(false);
    try {
      const base = buildApiUrl(this.apiBaseUrl, API_ROUTES.speechVoices);
      const url = code ? `${base}?language=${encodeURIComponent(code)}` : base;
      const response = await firstValueFrom(this.http.get<SpeechVoicesApiResponse>(url));
      if (revision !== this.voiceRevision) return;
      this.loadedKey = cacheKey;
      this.neuralEnabled.set(response.enabled && response.voices.length > 0);
      this.serverVoices.set(response.voices);


      if (response.enabled && response.voices.length > 0) {
        const stored = this.selectedVoiceId();
        const isValidStored = response.voices.some((v) => v.id === stored);
        if (!isValidStored) {
          this.setVoice(response.defaultVoice || response.voices[0].id);
        }
      }
    } catch {
      if (revision === this.voiceRevision) this.neuralEnabled.set(false);
    }
  }

  setVoice(voiceId: string): void {
    this.selectedVoiceId.set(voiceId);
    try {
      localStorage.setItem(STORAGE_KEYS.speechVoice, voiceId);
    } catch {
      // Ignore storage quota errors
    }
  }

  private initBrowserVoices(): void {
    if (typeof window === 'undefined' || !('speechSynthesis' in window)) {
      return;
    }

    const load = () => {
      this.browserVoices.set(window.speechSynthesis.getVoices());
    };

    load();
    window.speechSynthesis.addEventListener?.('voiceschanged', load);
    inject(DestroyRef).onDestroy(() => window.speechSynthesis.removeEventListener?.('voiceschanged', load));
  }

  pickBestBrowserVoice(targetLang: string): SpeechSynthesisVoice | null {
    const voices = this.matchingVoices();
    const explicit = voices.find(voice => voice.voiceURI === this.selectedVoiceId());
    if (explicit) return explicit;
    const locale = new Intl.Locale(targetLang);
    const matchesRegion = (voice: SpeechSynthesisVoice) =>
      voice.lang.toLowerCase() === [locale.language, locale.region].filter(Boolean).join('-').toLowerCase();
    return voices.find(matchesRegion) ?? voices.find(voice => voice.default) ?? voices[0] ?? null;
  }

  private readStoredVoice(): string {
    try {
      return localStorage.getItem(STORAGE_KEYS.speechVoice) ?? '';
    } catch {
      return '';
    }
  }

}
