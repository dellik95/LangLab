import { HttpClient } from '@angular/common/http';
import { computed, inject, Service, signal } from '@angular/core';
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

const DEFAULT_RATE: SpeechSpeed = 1;
const SLOW_RATE: SpeechSpeed = 0.75;
export interface SpeechPlaybackUrl {
  readonly url: string;
  readonly expiresAt: string;
}

const MAX_URL_CACHE_ENTRIES = 120;

@Service()
export class SpeechService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  private readonly audioCache = new Map<string, SpeechPlaybackUrl>();
  private activeAudio: HTMLAudioElement | null = null;
  private readonly session = inject(SessionStore);
  private readonly voiceLanguage = signal('');
  private voiceRevision = 0;
  private loadedLanguage?: string;
  private playGeneration = 0;

  readonly neuralEnabled = signal(false);
  readonly serverVoices = signal<readonly SpeechVoiceOption[]>([]);
  private readonly browserVoices = signal<readonly SpeechSynthesisVoice[]>([]);
  private readonly matchingVoices = computed(() => {
    const language = this.voiceLanguage().split('-')[0];
    return this.browserVoices().filter(v => v.lang.toLowerCase().split('-')[0] === language);
  });
  readonly selectedVoiceId = signal<string>(this.readStoredVoice());
  readonly rate = signal<SpeechSpeed>(this.readStoredRate());
  readonly isSpeaking = signal(false);
  readonly speakingText = signal<string | null>(null);
  readonly audioUnavailable = signal(false);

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
    if (this.loadedLanguage === code) return;
    const revision = ++this.voiceRevision;
    this.voiceLanguage.set(code);
    this.loadedLanguage = undefined;
    this.neuralEnabled.set(false);
    try {
      const base = buildApiUrl(this.apiBaseUrl, API_ROUTES.speechVoices);
      const url = code ? `${base}?language=${encodeURIComponent(code)}` : base;
      const response = await firstValueFrom(this.http.get<SpeechVoicesApiResponse>(url));
      if (revision !== this.voiceRevision) return;
      this.loadedLanguage = code;
      this.neuralEnabled.set(response.enabled && response.voices.length > 0);
      this.serverVoices.set(response.voices);
      this.audioUnavailable.set(false);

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

  setRate(nextRate: SpeechSpeed): void {
    this.rate.set(nextRate);
    if (this.activeAudio) {
      this.activeAudio.playbackRate = nextRate;
    }
    try {
      localStorage.setItem(STORAGE_KEYS.speechRate, String(nextRate));
    } catch {
      // Ignore storage quota errors
    }
  }

  toggleSlowMode(): void {
    this.setRate(this.rate() === SLOW_RATE ? DEFAULT_RATE : SLOW_RATE);
  }

  stop(): void {
    this.playGeneration++;
    if (this.activeAudio) {
      this.activeAudio.pause();
      this.activeAudio.currentTime = 0;
      this.activeAudio = null;
    }
    if (typeof window !== 'undefined' && 'speechSynthesis' in window) {
      try {
        window.speechSynthesis.cancel();
      } catch {
        // Ignore synthesis cancel errors
      }
    }
    this.isSpeaking.set(false);
    this.speakingText.set(null);
  }

  isSpeakingText(rawText: string | null | undefined): boolean {
    if (!rawText || !this.isSpeaking()) {
      return false;
    }
    return this.speakingText() === this.cleanText(rawText);
  }

  async speak(rawText: string, language = this.session.learningContext()?.language ?? ''): Promise<void> {
    const cleaned = this.cleanText(rawText);
    if (!cleaned) {
      return;
    }

    // Clicking the currently speaking phrase stops it cleanly
    if (this.isSpeaking() && this.speakingText() === cleaned) {
      this.stop();
      return;
    }

    this.stop();
    const requested = this.playGeneration;
    await this.ensureInitialized(language);
    if (requested !== this.playGeneration) return;

    if (this.neuralEnabled()) {
      const played = await this.playNeuralAudio(cleaned, language);
      if (played) {
        this.audioUnavailable.set(false);
        return;
      }
    }

    if (typeof window !== 'undefined' && 'speechSynthesis' in window) {
      this.audioUnavailable.set(false);
      this.playBrowserSpeech(cleaned, language);
    } else {
      this.audioUnavailable.set(true);
    }
  }

  private async playNeuralAudio(text: string, language: string): Promise<boolean> {
    const voice = this.selectedVoiceId() || this.serverVoices()[0]?.id || '';
    const cacheKey = JSON.stringify([language.trim().toLowerCase(), voice, text]);
    const generation = ++this.playGeneration;

    try {
      this.isSpeaking.set(true);
      this.speakingText.set(text);

      let playback = this.audioCache.get(cacheKey);
      if (!playback || Date.parse(playback.expiresAt) <= Date.now() + 30_000) {
        playback = await firstValueFrom(this.http.post<SpeechPlaybackUrl>(
          buildApiUrl(this.apiBaseUrl, API_ROUTES.speechSynthesize), { text, language, voice },
        ));
        if (this.playGeneration !== generation) return true;
        if (this.audioCache.size >= MAX_URL_CACHE_ENTRIES) {
          const oldest = this.audioCache.keys().next().value;
          if (oldest) this.audioCache.delete(oldest);
        }
        this.audioCache.set(cacheKey, playback);
      }
      const audio = new Audio(playback.url);
      audio.playbackRate = this.rate();
      this.activeAudio = audio;

      audio.onended = () => {
        if (this.activeAudio === audio) {
          this.activeAudio = null;
          this.isSpeaking.set(false);
          this.speakingText.set(null);
        }
      };

      audio.onerror = () => {
        this.audioCache.delete(cacheKey);
        if (this.activeAudio === audio) {
          this.activeAudio = null;
          this.isSpeaking.set(false);
          this.speakingText.set(null);
        }
      };

      await audio.play();
      return true;
    } catch {
      this.isSpeaking.set(false);
      this.speakingText.set(null);
      return false;
    }
  }

  private playBrowserSpeech(text: string, language: string): void {
    if (typeof window === 'undefined' || !('speechSynthesis' in window)) {
      return;
    }
    try {
      const utterance = new SpeechSynthesisUtterance(text);
      const targetLang = language.includes('-') ? language : new Intl.Locale(language).maximize().baseName;
      utterance.lang = targetLang;
      utterance.rate = this.rate();

      const bestVoice = this.pickBestBrowserVoice(targetLang);
      if (bestVoice) {
        utterance.voice = bestVoice;
        utterance.lang = bestVoice.lang;
      }

      this.isSpeaking.set(true);
      this.speakingText.set(text);

      utterance.onend = () => {
        this.isSpeaking.set(false);
        this.speakingText.set(null);
      };
      utterance.onerror = () => {
        this.isSpeaking.set(false);
        this.speakingText.set(null);
      };

      window.speechSynthesis.speak(utterance);
    } catch {
      this.isSpeaking.set(false);
      this.speakingText.set(null);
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
  }

  private pickBestBrowserVoice(targetLang: string): SpeechSynthesisVoice | null {
    const voices = this.matchingVoices();
    const explicit = voices.find(voice => voice.voiceURI === this.selectedVoiceId());
    if (explicit) return explicit;
    const locale = new Intl.Locale(targetLang);
    const matchesRegion = (voice: SpeechSynthesisVoice) =>
      voice.lang.toLowerCase() === [locale.language, locale.region].filter(Boolean).join('-').toLowerCase();
    return voices.find(matchesRegion) ?? voices.find(voice => voice.default) ?? voices[0] ?? null;
  }

  private cleanText(raw: string): string {
    return raw
      .replace(/\[[^\]]*\]/g, '')
      .replace(/___/g, ' ')
      .replace(/\s+/g, ' ')
      .trim();
  }

  private readStoredVoice(): string {
    try {
      return localStorage.getItem(STORAGE_KEYS.speechVoice) ?? '';
    } catch {
      return '';
    }
  }

  private readStoredRate(): SpeechSpeed {
    try {
      const raw = localStorage.getItem(STORAGE_KEYS.speechRate);
      return raw === '0.75' ? SLOW_RATE : DEFAULT_RATE;
    } catch {
      return DEFAULT_RATE;
    }
  }
}
