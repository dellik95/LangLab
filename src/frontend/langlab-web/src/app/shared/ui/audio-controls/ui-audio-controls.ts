import { Component, inject, OnInit } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SpeechService } from '../../../core/speech/speech.service';

@Component({
  selector: 'll-audio-controls',
  imports: [TranslatePipe],
  template: `
    <div class="inline-flex flex-wrap items-center gap-2">
      @if (speech.voices().length > 0) {
        <label class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-2.5 py-1.5 text-xs font-semibold text-[var(--color-text-primary)]">
          <span aria-hidden="true">{{ speech.neuralEnabled() ? '🎙️' : '🔊' }}</span>
          <span class="sr-only">{{ 'lesson.voiceLabel' | t }}</span>
          <select
            [value]="speech.selectedVoiceId()"
            (change)="onVoiceChange($event)"
            [attr.aria-label]="'lesson.voiceLabel' | t"
            class="bg-transparent text-xs font-semibold text-[var(--color-text-primary)] focus:outline-none cursor-pointer max-w-44"
          >
            @for (voice of speech.voices(); track voice.id) {
              <option [value]="voice.id" class="bg-[var(--color-surface-card)] text-[var(--color-text-primary)]">
                {{ voice.label }}
              </option>
            }
          </select>
        </label>
      }

      <button
        type="button"
        (click)="speech.toggleSlowMode()"
        [attr.aria-pressed]="speech.rate() === 0.75"
        class="inline-flex items-center gap-1.5 rounded-xl border px-3 py-1.5 text-xs font-semibold transition-colors cursor-pointer"
        [class.border-[var(--color-primary)]]="speech.rate() === 0.75"
        [class.bg-[var(--color-primary-soft)]]="speech.rate() === 0.75"
        [class.text-[var(--color-primary)]]="speech.rate() === 0.75"
        [class.border-[var(--color-border)]]="speech.rate() !== 0.75"
        [class.bg-[var(--color-surface-card)]]="speech.rate() !== 0.75"
        [class.text-[var(--color-text-primary)]]="speech.rate() !== 0.75"
        [class.hover:border-[var(--color-primary)]]="speech.rate() !== 0.75"
      >
        <span aria-hidden="true">{{ speech.rate() === 0.75 ? '🐢' : '▶' }}</span>
        <span>{{ (speech.rate() === 0.75 ? 'lesson.speedSlow' : 'lesson.speedNormal') | t }}</span>
      </button>

      @if (speech.isSpeaking()) {
        <button
          type="button"
          (click)="speech.stop()"
          class="inline-flex items-center gap-1 rounded-xl border border-[var(--color-danger)]/40 bg-[var(--color-danger-soft)] px-2.5 py-1.5 text-xs font-bold text-[var(--color-danger)] cursor-pointer"
        >
          ⏹ {{ 'lesson.stopAudio' | t }}
        </button>
      }
    </div>
  `,
})
export class UiAudioControls implements OnInit {
  protected readonly speech = inject(SpeechService);

  ngOnInit(): void {
    void this.speech.ensureInitialized();
  }

  protected onVoiceChange(event: Event): void {
    const voiceId = (event.target as HTMLSelectElement).value;
    if (voiceId) {
      this.speech.setVoice(voiceId);
    }
  }
}
