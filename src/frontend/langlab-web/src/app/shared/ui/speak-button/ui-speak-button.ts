import { Component, inject, input } from '@angular/core';
import { SpeechService } from '../../../core/speech/speech.service';

@Component({
  selector: 'll-speak-button',
  template: `
    @if (variant() === 'pill') {
      <button
        type="button"
        (click)="onSpeak()"
        [attr.aria-label]="ariaLabel() || label() || text()"
        class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3 py-1.5 text-xs font-bold text-[var(--color-primary-on-soft)] hover:border-[var(--color-primary)] cursor-pointer transition-colors"
      >
        <span aria-hidden="true">🔊</span>
        @if (label()) {
          <span>{{ label() }}</span>
        }
      </button>
    } @else {
      <button
        type="button"
        (click)="onSpeak()"
        [attr.aria-label]="ariaLabel() || text()"
        class="inline-flex shrink-0 items-center justify-center rounded-full bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)] hover:opacity-85 cursor-pointer transition-opacity"
        [class.h-6]="size() === 'xs'"
        [class.w-6]="size() === 'xs'"
        [class.h-7]="size() === 'sm'"
        [class.w-7]="size() === 'sm'"
        [class.h-8]="size() === 'md'"
        [class.w-8]="size() === 'md'"
        [class.text-xs]="size() !== 'md'"
        [class.text-sm]="size() === 'md'"
      >
        <span aria-hidden="true">🔊</span>
      </button>
    }
  `,
})
export class UiSpeakButton {
  private readonly speech = inject(SpeechService);

  readonly text = input.required<string>();
  readonly lang = input('es-ES');
  readonly variant = input<'icon' | 'pill'>('icon');
  readonly size = input<'xs' | 'sm' | 'md'>('sm');
  readonly label = input<string | null>(null);
  readonly ariaLabel = input<string | null>(null);

  protected onSpeak(): void {
    const val = this.text().trim();
    if (!val) return;
    void this.speech.speak(val, this.lang());
  }
}
