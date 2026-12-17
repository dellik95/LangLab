import { DestroyRef, inject, Service, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationStart, Router } from '@angular/router';
import { Subject } from 'rxjs';
import { BrowserSpeech } from './browser-speech';
import { SpeechCache } from './speech-cache';
import { SpeechVoices, type SpeechSpeed } from './speech-voices';
import { SessionStore } from '../session/session.store';
import { STORAGE_KEYS } from '../constants/app.constants';

export type { SpeechPlaybackUrl } from './speech-cache';
export type { SpeechSpeed, SpeechVoiceOption } from './speech-voices';

const DEFAULT_RATE: SpeechSpeed = 1;
const SLOW_RATE: SpeechSpeed = 0.75;

@Service()
export class SpeechService {
  private readonly session = inject(SessionStore);
  private readonly catalog = inject(SpeechVoices);
  private readonly cache = inject(SpeechCache);
  private readonly browser = new BrowserSpeech();
  private readonly cancelled = new Subject<void>();
  private activeAudio: HTMLAudioElement | null = null;
  private generation = 0;
  private language = '';
  readonly voices = this.catalog.voices;
  readonly supported = this.catalog.supported;
  readonly selectedVoiceId = this.catalog.selectedVoiceId;
  readonly neuralEnabled = this.catalog.neuralEnabled;
  readonly serverVoices = this.catalog.serverVoices;
  readonly rate = signal<SpeechSpeed>(this.readStoredRate());
  readonly isSpeaking = signal(false);
  readonly speakingText = signal<string | null>(null);
  readonly audioUnavailable = signal(false);

  constructor() {
    inject(Router, { optional: true })?.events.pipe(takeUntilDestroyed()).subscribe(event => {
      if (event instanceof NavigationStart) this.stop();
    });
    inject(DestroyRef).onDestroy(() => this.stop());
  }

  ensureInitialized(language?: string) {
    return this.catalog.ensureInitialized(language);
  }

  setVoice(id: string) {
    this.catalog.setVoice(id);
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

  stop() {
    this.generation++;
    this.cancelled.next();
    this.clearAudio();
    this.browser.stop();
    this.isSpeaking.set(false);
    this.speakingText.set(null);
  }

  private clearAudio() {
    const audio = this.activeAudio;
    if (!audio) return;
    this.activeAudio = null;
    audio.onended = audio.onerror = null;
    audio.pause();
    audio.removeAttribute('src');
  }

  isSpeakingText(rawText: string | null | undefined): boolean {
    if (!rawText || !this.isSpeaking()) {
      return false;
    }
    return this.speakingText() === this.cleanText(rawText);
  }

  async speak(rawText: string, language = this.session.learningContext()?.language ?? '') {
    const text = this.cleanText(rawText);
    if (!text) return;
    const toggle = this.isSpeakingText(text) && this.language === language;
    this.stop();
    if (toggle) return;
    const generation = this.generation;
    this.language = language;
    this.isSpeaking.set(true);
    this.speakingText.set(text);
    this.audioUnavailable.set(false);
    const finish = (failed: boolean) => {
      if (generation !== this.generation) return;
      this.clearAudio();
      this.isSpeaking.set(false);
      this.speakingText.set(null);
      this.audioUnavailable.set(failed);
    };
    let fallbackStarted = false;
    const fallback = () => {
      if (generation !== this.generation || fallbackStarted) return;
      fallbackStarted = true;
      this.clearAudio();
      this.browser.play(text, language, this.rate(), this.catalog, finish);
    };
    await this.ensureInitialized(language);
    if (generation !== this.generation) return;
    if (!this.neuralEnabled()) return fallback();
    try {
      const voice = this.selectedVoiceId() || this.serverVoices()[0]?.id || '';
      const playback = await this.cache.resolve(text, language, voice, this.cancelled);
      if (generation !== this.generation) return;
      const audio = new Audio(playback.url);
      this.activeAudio = audio;
      audio.playbackRate = this.rate();
      audio.onended = () => finish(false);
      audio.onerror = () => {
        if (generation !== this.generation) return;
        playback.invalidate();
        fallback();
      };
      await audio.play();
    } catch {
      fallback();
    }
  }

  private cleanText(raw: string): string {
    return raw
      .replace(/\[[^\]]*\]/g, '')
      .replace(/___/g, ' ')
      .replace(/\s+/g, ' ')
      .trim();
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
