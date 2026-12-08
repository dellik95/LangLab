import { HttpClient } from '@angular/common/http';
import { computed, inject, Service, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { API_ROUTES, STORAGE_KEYS } from '../constants/app.constants';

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
const MAX_BLOB_CACHE_ENTRIES = 120;

@Service()
export class SpeechService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  private readonly audioCache = new Map<string, string>();
  private activeAudio: HTMLAudioElement | null = null;
  private voicesLoadedFromServer = false;
  private playGeneration = 0;

  readonly neuralEnabled = signal(false);
  readonly serverVoices = signal<readonly SpeechVoiceOption[]>([]);
  readonly browserSpanishVoices = signal<readonly SpeechSynthesisVoice[]>([]);
  readonly selectedVoiceId = signal<string>(this.readStoredVoice());
  readonly rate = signal<SpeechSpeed>(this.readStoredRate());
  readonly isSpeaking = signal(false);
  readonly speakingText = signal<string | null>(null);
  readonly audioUnavailable = signal(false);

  readonly voices = computed<readonly SpeechVoiceOption[]>(() => {
    if (this.neuralEnabled() && this.serverVoices().length > 0) {
      return this.serverVoices();
    }
    return this.browserSpanishVoices().map((v) => ({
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

  async ensureInitialized(language?: string): Promise<void> {
    if (this.voicesLoadedFromServer && !language) {
      return;
    }
    this.voicesLoadedFromServer = true;
    try {
      const base = buildApiUrl(this.apiBaseUrl, API_ROUTES.speechVoices);
      const url = language ? `${base}?language=${encodeURIComponent(language)}` : base;
      const response = await firstValueFrom(this.http.get<SpeechVoicesApiResponse>(url));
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
      this.neuralEnabled.set(false);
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

  async speak(rawText: string, language = 'es'): Promise<void> {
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
    await this.ensureInitialized();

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

      let blobUrl = this.audioCache.get(cacheKey);
      if (!blobUrl) {
        const blob = await firstValueFrom(
          this.http.post(
            buildApiUrl(this.apiBaseUrl, API_ROUTES.speechSynthesize),
            { text, language, voice },
            { responseType: 'blob' },
          ),
        );
        if (this.playGeneration !== generation) {
          return true;
        }
        if (!blob || blob.size === 0) {
          this.isSpeaking.set(false);
          this.speakingText.set(null);
          return false;
        }

        if (this.audioCache.size >= MAX_BLOB_CACHE_ENTRIES) {
          const oldestKey = this.audioCache.keys().next().value;
          if (oldestKey) {
            URL.revokeObjectURL(this.audioCache.get(oldestKey)!);
            this.audioCache.delete(oldestKey);
          }
        }

        blobUrl = URL.createObjectURL(blob);
        this.audioCache.set(cacheKey, blobUrl);
      }

      if (this.playGeneration !== generation) {
        return true;
      }

      const audio = new Audio(blobUrl);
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
      const targetLang = language === 'es' ? 'es-ES' : language;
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
      const all = window.speechSynthesis.getVoices();
      const spanish = all
        .filter((v) => v.lang.toLowerCase().startsWith('es'))
        .sort((a, b) => this.scoreSpanishVoice(b) - this.scoreSpanishVoice(a));
      this.browserSpanishVoices.set(spanish);
    };

    load();
    window.speechSynthesis.addEventListener?.('voiceschanged', load);
  }

  private pickBestBrowserVoice(targetLang: string): SpeechSynthesisVoice | null {
    const spanishVoices = this.browserSpanishVoices();
    if (spanishVoices.length === 0) {
      return null;
    }
    const preferredId = this.selectedVoiceId();
    const explicit = spanishVoices.find((v) => v.voiceURI === preferredId);
    if (explicit) {
      return explicit;
    }
    const exactLang = spanishVoices.find((v) => v.lang.toLowerCase() === targetLang.toLowerCase());
    return exactLang ?? spanishVoices[0] ?? null;
  }

  private scoreSpanishVoice(voice: SpeechSynthesisVoice): number {
    let score = 0;
    const name = voice.name.toLowerCase();
    const lang = voice.lang.toLowerCase();

    if (lang === 'es-es') score += 40;
    else if (lang.startsWith('es-')) score += 20;

    if (name.includes('natural') || name.includes('neural')) score += 60;
    if (name.includes('google')) score += 45;
    if (name.includes('online')) score += 35;
    if (name.includes('elvira') || name.includes('alvaro') || name.includes('helena') || name.includes('pablo')) {
      score += 25;
    }
    if (!voice.localService) score += 15;
    return score;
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
