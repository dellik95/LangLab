import { Component, inject, input, OnDestroy, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { PracticeApiService } from '../../../core/practice/practice-api.service';
import { SessionStore } from '../../../core/session/session.store';
import { SpeechService } from '../../../core/speech/speech.service';
import { CharPaletteInput } from '../../../shared/ui/char-palette-input/char-palette-input';
import { UiAlert, UiIcon } from '../../../shared/ui';

@Component({
  selector: 'll-practice-dictation-renderer',
  host: { class: 'block space-y-4' },
  imports: [CharPaletteInput, TranslatePipe, UiAlert, UiIcon],
  template: `
    <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-pastel-lavender)] p-4 sm:p-5 space-y-3">
      <div class="flex flex-wrap items-center gap-2.5">
        <button
          type="button"
          [disabled]="loadingAudio()"
          (click)="playAudio(1)"
          class="inline-flex items-center gap-2 rounded-xl bg-[var(--color-primary)] px-4 py-2.5 text-xs sm:text-sm font-bold text-white hover:opacity-95 disabled:opacity-50 cursor-pointer"
        >
          <ll-icon [name]="playing() ? 'square' : 'volume'" [size]="15" />
          <span>{{ playing() ? ('lesson.stop' | t) : ('practice.dictationPlayNormal' | t) }}</span>
        </button>

        <button
          type="button"
          [disabled]="loadingAudio()"
          (click)="playAudio(0.75)"
          class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2.5 text-xs sm:text-sm font-bold text-[var(--color-text-primary)] hover:border-[var(--color-primary)] disabled:opacity-50 cursor-pointer"
        >
          <ll-icon name="clock" [size]="14" />
          <span>{{ 'practice.dictationPlaySlow' | t }} (0.75x)</span>
        </button>

        <button
          type="button"
          (click)="toggleTranscript()"
          [attr.aria-expanded]="transcriptOpen()"
          class="ml-auto inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-2 text-xs font-bold text-[var(--color-text-secondary)] hover:text-[var(--color-text-primary)] cursor-pointer"
        >
          <span>{{ transcriptOpen() ? ('practice.hideTranscript' | t) : ('practice.showTranscriptWcag' | t) }}</span>
        </button>
      </div>

      @if (audioFallbackNotice()) {
        <ll-alert tone="warning" [message]="'practice.dictationAudioUnavailable' | t" />
      }

      @if (transcriptOpen() && transcriptText(); as tr) {
        <div
          class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-4 py-3 text-sm font-semibold text-[var(--color-text-primary)]"
          [attr.lang]="targetLanguage()"
        >
          {{ tr }}
        </div>
      }
    </div>

    <ll-char-palette-input
      inputId="dictation-input"
      [label]="'practice.dictationInputLabel' | t"
      [placeholder]="'practice.dictationPlaceholder' | t"
      [targetLanguage]="targetLanguage()"
      [value]="value()"
      (valueChange)="valueChange.emit($event)"
    />
  `,
})
export class PracticeDictationRenderer implements OnDestroy {
  private readonly practiceApi = inject(PracticeApiService);
  private readonly session = inject(SessionStore);
  private readonly speech = inject(SpeechService);

  readonly sessionId = input.required<string>();
  readonly sessionItemId = input.required<string>();
  readonly targetLanguage = input<string>('es');
  readonly value = input<string>('');
  readonly disabled = input<boolean>(false);
  readonly valueChange = output<string>();

  protected readonly loadingAudio = signal(false);
  protected readonly playing = signal(false);
  protected readonly audioFallbackNotice = signal(false);
  protected readonly transcriptOpen = signal(false);
  protected readonly transcriptText = signal<string | null>(null);

  private activeAudio: HTMLAudioElement | null = null;
  private cachedItemId: string | null = null;

  ngOnDestroy(): void {
    this.stopAudio();
  }

  protected async playAudio(speed: 1 | 0.75): Promise<void> {
    if (this.playing()) {
      this.stopAudio();
      return;
    }

    const itemId = this.sessionItemId();
    if (this.cachedItemId !== itemId) {
      this.transcriptText.set(null);
      this.cachedItemId = itemId;
    }

    this.loadingAudio.set(true);
    this.audioFallbackNotice.set(false);

    if (!this.session.hasNeuralTts()) {
      try {
        await this.fallbackSpeakOrTranscript(speed);
      } finally {
        this.loadingAudio.set(false);
      }
      return;
    }

    try {
      const playback = await firstValueFrom(this.practiceApi.getDictationAudio(this.sessionId(), itemId));
      if (itemId !== this.sessionItemId()) return;
      const audio = new Audio(playback.url);
      audio.playbackRate = speed;
      this.activeAudio = audio;
      this.playing.set(true);
      audio.onended = () => {
        this.playing.set(false);
        this.activeAudio = null;
      };
      audio.onerror = () => {
        this.playing.set(false);
        this.activeAudio = null;
      };
      await audio.play();
    } catch {
      await this.fallbackSpeakOrTranscript(speed);
    } finally {
      this.loadingAudio.set(false);
    }
  }

  protected async toggleTranscript(): Promise<void> {
    if (this.transcriptOpen()) {
      this.transcriptOpen.set(false);
      return;
    }

    await this.ensureTranscriptLoaded();
    this.transcriptOpen.set(true);
  }

  private async fallbackSpeakOrTranscript(speed: 1 | 0.75): Promise<void> {
    await this.ensureTranscriptLoaded();
    const text = this.transcriptText();
    if (text && typeof window !== 'undefined' && 'speechSynthesis' in window) {
      this.speech.setRate(speed);
      await this.speech.speak(text, this.targetLanguage());
    } else {
      this.audioFallbackNotice.set(true);
      this.transcriptOpen.set(true);
    }
  }

  private async ensureTranscriptLoaded(): Promise<void> {
    if (this.transcriptText() && this.cachedItemId === this.sessionItemId()) {
      return;
    }
    try {
      const dto = await firstValueFrom(
        this.practiceApi.getDictationTranscript(this.sessionId(), this.sessionItemId()),
      );
      this.transcriptText.set(dto.transcript);
      this.cachedItemId = this.sessionItemId();
    } catch {
      // Ignore if unavailable
    }
  }

  private stopAudio(): void {
    if (this.activeAudio) {
      this.activeAudio.pause();
      this.activeAudio.currentTime = 0;
      this.activeAudio = null;
    }
    this.playing.set(false);
  }

}
