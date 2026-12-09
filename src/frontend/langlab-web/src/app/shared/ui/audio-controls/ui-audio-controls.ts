import { Component, computed, ElementRef, inject, OnInit, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SpeechService } from '../../../core/speech/speech.service';
import { UiIcon } from '../icon/ui-icon';

@Component({
  selector: 'll-audio-controls',
  host: {
    class: 'inline-block',
    '(document:keydown.escape)': 'onEscape()',
    '(document:mousedown)': 'onDocumentMouseDown($event)',
  },
  imports: [TranslatePipe, UiIcon],
  template: `
    <div class="inline-flex flex-wrap items-center gap-2">
      @if (speech.voices().length > 0) {
        <div class="relative">
          <button
            type="button"
            (click)="toggleMenu($event)"
            (keydown)="onTriggerKeyDown($event)"
            aria-haspopup="listbox"
            [attr.aria-expanded]="menuOpen()"
            [attr.aria-label]="('lesson.voiceLabel' | t) + ': ' + selectedVoiceLabel()"
            class="inline-flex items-center gap-2 rounded-xl border px-3 py-1.5 text-xs font-semibold transition-colors cursor-pointer max-w-60"
            [class.border-[var(--color-primary)]]="menuOpen()"
            [class.bg-[var(--color-primary-soft)]]="menuOpen()"
            [class.text-[var(--color-primary-on-soft)]]="menuOpen()"
            [class.border-[var(--color-border)]]="!menuOpen()"
            [class.bg-[var(--color-surface-card)]]="!menuOpen()"
            [class.text-[var(--color-text-primary)]]="!menuOpen()"
            [class.hover:border-[var(--color-primary)]]="!menuOpen()"
          >
            <span class="shrink-0" aria-hidden="true">{{ speech.neuralEnabled() ? '🎙️' : '🔊' }}</span>
            <span class="truncate min-w-0">{{ selectedVoiceLabel() }}</span>
            <svg
              width="13"
              height="13"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2.2"
              stroke-linecap="round"
              stroke-linejoin="round"
              aria-hidden="true"
              class="shrink-0 opacity-70 transition-transform duration-150"
              [class.rotate-180]="menuOpen()"
            >
              <polyline points="6 9 12 15 18 9" />
            </svg>
          </button>

          @if (menuOpen()) {
            <div
              role="listbox"
              [attr.aria-label]="'lesson.voiceLabel' | t"
              class="absolute left-0 top-full mt-2 z-50 w-72 max-w-[calc(100vw-2rem)] rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-1.5 shadow-xl space-y-0.5 max-h-64 overflow-y-auto"
            >
              <div class="px-2.5 py-1.5 text-[11px] font-bold uppercase tracking-wider text-[var(--color-text-secondary)] border-b border-[var(--color-border)] mb-1">
                {{ 'lesson.voiceLabel' | t }}
              </div>

              @for (voice of speech.voices(); track voice.id) {
                <button
                  type="button"
                  role="option"
                  [attr.aria-selected]="speech.selectedVoiceId() === voice.id"
                  (click)="selectVoice(voice.id)"
                  class="w-full flex items-center justify-between gap-2.5 rounded-xl px-2.5 py-2 text-left text-xs transition-colors cursor-pointer"
                  [class.bg-[var(--color-primary-soft)]]="speech.selectedVoiceId() === voice.id"
                  [class.text-[var(--color-primary-on-soft)]]="speech.selectedVoiceId() === voice.id"
                  [class.font-bold]="speech.selectedVoiceId() === voice.id"
                  [class.text-[var(--color-text-primary)]]="speech.selectedVoiceId() !== voice.id"
                  [class.font-medium]="speech.selectedVoiceId() !== voice.id"
                  [class.hover:bg-[var(--color-surface-subtle)]]="speech.selectedVoiceId() !== voice.id"
                >
                  <div class="min-w-0 flex-1 flex items-center gap-2">
                    <span class="truncate">{{ voice.label }}</span>
                    @if (voice.language) {
                      <span
                        class="shrink-0 rounded-md px-1.5 py-0.5 text-[10px] font-bold uppercase"
                        [class.bg-[var(--color-primary)]/15]="speech.selectedVoiceId() === voice.id"
                        [class.bg-[var(--color-surface-subtle)]]="speech.selectedVoiceId() !== voice.id"
                        [class.text-[var(--color-text-secondary)]]="speech.selectedVoiceId() !== voice.id"
                      >
                        {{ voice.language }}
                      </span>
                    }
                  </div>
                  @if (speech.selectedVoiceId() === voice.id) {
                    <ll-icon name="check" [size]="14" class="shrink-0 text-[var(--color-primary)]" />
                  }
                </button>
              }
            </div>
          }
        </div>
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
    </div>
  `,
})
export class UiAudioControls implements OnInit {
  private readonly hostRef = inject(ElementRef<HTMLElement>);
  protected readonly speech = inject(SpeechService);
  protected readonly menuOpen = signal(false);

  protected readonly selectedVoiceLabel = computed(() => {
    const voices = this.speech.voices();
    const active = voices.find((v) => v.id === this.speech.selectedVoiceId()) ?? voices[0];
    return active?.label ?? '';
  });

  ngOnInit(): void {
    void this.speech.ensureInitialized();
  }

  protected toggleMenu(event: MouseEvent): void {
    event.stopPropagation();
    this.menuOpen.update((v) => !v);
  }

  protected selectVoice(voiceId: string): void {
    if (voiceId) {
      this.speech.setVoice(voiceId);
    }
    this.menuOpen.set(false);
  }

  protected onTriggerKeyDown(event: KeyboardEvent): void {
    const voices = this.speech.voices();
    if (voices.length === 0) return;

    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      if (!this.menuOpen()) {
        this.menuOpen.set(true);
        return;
      }
      const idx = Math.max(0, voices.findIndex((v) => v.id === this.speech.selectedVoiceId()));
      const delta = event.key === 'ArrowDown' ? 1 : -1;
      const next = voices[(idx + delta + voices.length) % voices.length];
      if (next) {
        this.speech.setVoice(next.id);
      }
    }
  }

  protected onEscape(): void {
    if (this.menuOpen()) {
      this.menuOpen.set(false);
    }
  }

  protected onDocumentMouseDown(event: MouseEvent): void {
    if (!this.menuOpen()) return;
    const target = event.target as Node | null;
    if (target && !this.hostRef.nativeElement.contains(target)) {
      this.menuOpen.set(false);
    }
  }
}
