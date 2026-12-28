import { Component, computed, inject, input } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SpeechService } from '../../../core/speech/speech.service';
import { UiIcon } from '../icon/ui-icon';

@Component({
  selector: 'll-speak-button',
  imports: [TranslatePipe, UiIcon],
  template: `
    @if (variant() === 'pill') {
      <button
        type="button"
        (click)="onSpeak()"
        [attr.aria-pressed]="isActive()"
        [attr.aria-label]="isActive() ? ('lesson.stopAudio' | t) : (ariaLabel() || label() || text())"
        class="inline-flex items-center gap-1.5 rounded-xl border px-3 py-1.5 text-xs font-bold cursor-pointer transition-colors"
        [class.border-[var(--color-danger)]/50]="isActive()"
        [class.bg-[var(--color-danger-soft)]]="isActive()"
        [class.text-[var(--color-danger)]]="isActive()"
        [class.border-[var(--color-border)]]="!isActive()"
        [class.bg-[var(--color-surface-canvas)]]="!isActive()"
        [class.text-[var(--color-primary-on-soft)]]="!isActive()"
        [class.hover:border-[var(--color-primary)]]="!isActive()"
      >
        <ll-icon [name]="isActive() ? 'square' : 'volume'" [size]="14" />
        @if (isActive()) {
          <span>{{ 'lesson.stopAudio' | t }}</span>
        } @else if (label()) {
          <span>{{ label() }}</span>
        }
      </button>
    } @else {
      <button
        type="button"
        (click)="onSpeak()"
        [attr.aria-pressed]="isActive()"
        [attr.aria-label]="isActive() ? ('lesson.stopAudio' | t) : (ariaLabel() || text())"
        class="inline-flex shrink-0 items-center justify-center rounded-full hover:opacity-85 cursor-pointer transition-colors"
        [class.bg-[var(--color-danger-soft)]]="isActive()"
        [class.text-[var(--color-danger)]]="isActive()"
        [class.ring-1]="isActive()"
        [class.ring-[var(--color-danger)]/40]="isActive()"
        [class.bg-[var(--color-primary-soft)]]="!isActive()"
        [class.text-[var(--color-primary-on-soft)]]="!isActive()"
        [class.h-6]="size() === 'xs'"
        [class.w-6]="size() === 'xs'"
        [class.h-7]="size() === 'sm'"
        [class.w-7]="size() === 'sm'"
        [class.h-8]="size() === 'md'"
        [class.w-8]="size() === 'md'"
      >
        <ll-icon [name]="isActive() ? 'square' : 'volume'" [size]="iconSize()" />
      </button>
    }
  `,
})
export class UiSpeakButton {
  private readonly speech = inject(SpeechService);

  readonly text = input.required<string>();
  readonly lang = input<string>();
  readonly variant = input<'icon' | 'pill'>('icon');
  readonly size = input<'xs' | 'sm' | 'md'>('sm');
  readonly label = input<string | null>(null);
  readonly ariaLabel = input<string | null>(null);

  protected readonly isActive = computed(() => this.speech.isSpeakingText(this.text()));
  protected readonly iconSize = computed(() => (this.size() === 'xs' ? 12 : this.size() === 'sm' ? 14 : 15));

  protected onSpeak(): void {
    const val = this.text().trim();
    if (!val) return;
    if (this.isActive()) {
      this.speech.stop();
      return;
    }
    void this.speech.speak(val, this.lang());
  }
}
