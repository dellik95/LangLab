import { Component, computed, input, signal } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiIcon, type UiIconName } from '../icon/ui-icon';
import { UiInteractiveText } from '../word-popover/ui-interactive-text';
import { UiRichText } from '../rich-text/ui-rich-text';
import type { HandbookListeningData } from './handbook.models';

@Component({
  selector: 'll-handbook-listening-block',
  imports: [TranslatePipe, UiBadge, UiButton, UiIcon, UiInteractiveText, UiRichText],
  host: { class: 'block min-w-0' },
  template: `
    @let listen = data();
    <div id="handbook-listening" class="scroll-mt-24 rounded-3xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 sm:p-6 shadow-2xs space-y-4 text-left">
      <div class="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--color-border)] pb-3">
        <div class="flex items-center gap-3">
          <span class="inline-flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]">
            <ll-icon [name]="customIcon() ?? 'volume'" [size]="18" />
          </span>
          <div>
            <h3 class="text-lg sm:text-xl font-extrabold text-[var(--color-text-primary)]">
              {{ heading() || ('builder.blockListening' | t) }}
            </h3>
            <p class="text-xs text-[var(--color-text-secondary)]">
              {{ 'builder.blockListeningDesc' | t }}
            </p>
          </div>
        </div>
        @if (listen.questions.length > 0) {
          <ll-badge [tone]="score().correct === listen.questions.length ? 'success' : 'primary'">
            {{ score().correct }} / {{ listen.questions.length }}
          </ll-badge>
        }
      </div>

      <!-- Audio Controls -->
      <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-4 space-y-3">
        @if (listen.audioUrl) {
          <audio controls [src]="listen.audioUrl" class="w-full h-10"></audio>
        } @else if (listen.transcript && speechSupported()) {
          <div class="flex flex-wrap items-center gap-2">
            <ll-button size="sm" variant="primary" (clicked)="speak(listen.transcript)">
              <ll-icon [name]="isSpeaking(listen.transcript) ? 'square' : 'play'" [size]="14" />
              {{ (isSpeaking(listen.transcript) ? 'lesson.stopAudio' : 'lesson.listen') | t }}
            </ll-button>
            <ll-button size="sm" variant="secondary" (clicked)="showTranscript.set(!showTranscript())">
              <ll-icon name="eye" [size]="14" />
              {{ (showTranscript() ? 'builder.hideTranscript' : 'builder.showTranscript') | t }}
            </ll-button>
          </div>
        }

        @if (listen.audioUrl && listen.transcript) {
          <div>
            <ll-button size="sm" variant="secondary" (clicked)="showTranscript.set(!showTranscript())">
              <ll-icon name="eye" [size]="14" />
              {{ (showTranscript() ? 'builder.hideTranscript' : 'builder.showTranscript') | t }}
            </ll-button>
          </div>
        }

        @if (showTranscript() && listen.transcript) {
          <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-3.5 space-y-1.5">
            <p class="text-sm font-bold text-[var(--color-text-primary)] leading-relaxed">
              <ll-interactive-text
                [text]="listen.transcript"
                [targetLanguage]="targetLanguage()"
                [lessonId]="lessonId()"
              />
            </p>
            @if (listen.translation) {
              <p class="text-xs text-[var(--color-text-secondary)]">{{ listen.translation }}</p>
            }
          </div>
        }
      </div>

      <!-- Comprehension Questions -->
      @if (listen.questions.length > 0) {
        <div class="space-y-3">
          @for (q of listen.questions; track $index; let qIdx = $index) {
            @let chosen = choiceFor(qIdx);
            <div
              [id]="'handbook-listening-' + (questionOffset() + qIdx)"
              class="scroll-mt-24 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3.5 space-y-2.5"
            >
              <p class="text-sm font-bold text-[var(--color-text-primary)]">
                {{ qIdx + 1 }}. {{ q.prompt }}
              </p>
              <div class="grid gap-2 sm:grid-cols-3">
                @for (opt of q.options; track $index; let oIdx = $index) {
                  <button
                    type="button"
                    (click)="pick(qIdx, oIdx)"
                    [attr.aria-pressed]="chosen === oIdx"
                    class="rounded-xl border px-3 py-2 text-left text-xs sm:text-sm font-semibold transition-all cursor-pointer"
                    [class.border-[var(--color-success)]]="chosen !== undefined && oIdx === q.answer"
                    [class.bg-[var(--color-success-soft)]]="chosen !== undefined && oIdx === q.answer"
                    [class.text-[var(--color-success)]]="chosen !== undefined && oIdx === q.answer"
                    [class.border-[var(--color-danger)]]="chosen === oIdx && oIdx !== q.answer"
                    [class.bg-[var(--color-danger-soft)]]="chosen === oIdx && oIdx !== q.answer"
                    [class.text-[var(--color-danger)]]="chosen === oIdx && oIdx !== q.answer"
                    [class.border-[var(--color-border)]]="chosen === undefined || (oIdx !== q.answer && chosen !== oIdx)"
                    [class.bg-[var(--color-surface-card)]]="chosen === undefined || (oIdx !== q.answer && chosen !== oIdx)"
                    [class.text-[var(--color-text-primary)]]="chosen === undefined || (oIdx !== q.answer && chosen !== oIdx)"
                  >
                    {{ opt }}
                  </button>
                }
              </div>
              @if (chosen !== undefined && q.why) {
                <div class="rounded-xl bg-[var(--color-pastel-lavender)] px-3 py-2 text-xs text-[var(--color-text-primary)]">
                  <ll-rich-text [content]="q.why" [inline]="true" />
                </div>
              }
            </div>
          }
        </div>
      }
    </div>
  `,
})
export class HandbookListeningBlock extends HandbookPart {
  readonly data = input.required<HandbookListeningData>();
  readonly questionOffset = input(0);
  readonly heading = input<string>('');
  readonly customIcon = input<UiIconName | null>(null);

  protected readonly showTranscript = signal(false);

  protected readonly score = computed(() => {
    const offset = this.questionOffset();
    const map = this.state().listeningAnswers;
    let correct = 0;
    this.data().questions.forEach((q, idx) => {
      if (map[String(offset + idx)] === q.answer) correct++;
    });
    return { correct };
  });

  protected choiceFor(localIdx: number): number | undefined {
    return this.state().listeningAnswers[String(this.questionOffset() + localIdx)];
  }

  protected pick(localIdx: number, oIdx: number): void {
    const globalIdx = this.questionOffset() + localIdx;
    this.updateState(
      (prev) => ({
        ...prev,
        listeningAnswers: { ...prev.listeningAnswers, [String(globalIdx)]: oIdx },
      }),
      `handbook-listening-${globalIdx}`,
    );
  }
}
