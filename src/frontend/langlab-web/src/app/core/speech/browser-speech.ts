import type { SpeechVoices } from './speech-voices';

export class BrowserSpeech {
  private current?: SpeechSynthesisUtterance;

  play(text: string, language: string, rate: number, voices: SpeechVoices, done: (failed: boolean) => void) {
    if (typeof window === 'undefined' || !window.speechSynthesis) return done(true);
    try {
      const utterance = new SpeechSynthesisUtterance(text);
      const target = language.includes('-') ? language : new Intl.Locale(language).maximize().baseName;
      const voice = voices.pickBestBrowserVoice(target);
      if (voice) utterance.voice = voice;
      utterance.lang = voice?.lang ?? target;
      utterance.rate = rate;
      this.current = utterance;
      const finish = (failed: boolean) => {
        if (this.current !== utterance) return;
        this.current = undefined;
        done(failed);
      };
      utterance.onend = () => finish(false);
      utterance.onerror = () => finish(true);
      window.speechSynthesis.speak(utterance);
    } catch {
      this.current = undefined;
      done(true);
    }
  }

  stop() {
    if (!this.current) return;
    this.current.onend = this.current.onerror = null;
    this.current = undefined;
    window.speechSynthesis.cancel();
  }
}
