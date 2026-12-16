import { Component, input, output, signal } from '@angular/core';
import { RelatedExpressionDto, TranslationResultDto } from '../../../core/ai/ai.models';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge, UiButton, UiCard, UiIcon } from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';

@Component({
  selector: 'll-translator-insights-panel',
  host: { class: 'block' },
  imports: [TranslatePipe, UiBadge, UiButton, UiCard, UiIcon, UiSpeakButton],
  template: `
    @if (result(); as res) {
      <div class="space-y-5">
        @if (res.explanation) {
        <!-- Explanation & Grammar Breakdown (soft lavender tinted block matching ai-translator-uk.png) -->
        <div class="rounded-2xl border border-[var(--color-primary)]/18 bg-[var(--color-primary-soft)]/50 p-5 sm:p-6 space-y-4">
          <div class="flex flex-wrap items-center justify-between gap-2">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2.5">
              <span class="inline-flex h-7 w-7 items-center justify-center rounded-full bg-[var(--color-surface-card)] text-[var(--color-primary-on-soft)]">
                <ll-icon name="info" [size]="16" />
              </span>
              <span>{{ 'ai.explanationTitle' | t }}</span>
            </h2>
            <ll-badge tone="primary">{{ res.levelCode }}</ll-badge>
          </div>

          <p class="text-sm text-[var(--color-text-primary)] leading-relaxed">
            {{ res.explanation }}
          </p>

          @if (res.grammarBreakdown.length > 0) {
            <ul class="space-y-2 pt-3 border-t border-[var(--color-primary)]/15">
              @for (item of res.grammarBreakdown; track item.term) {
                <li class="flex flex-wrap items-baseline gap-2 text-sm">
                  <span class="font-extrabold text-[var(--color-primary-on-soft)]" lang="es">{{ item.term }}</span>
                  <span class="text-[var(--color-text-secondary)]">—</span>
                  <span class="font-semibold text-[var(--color-text-primary)]">{{ item.meaning }}</span>
                  @if (item.grammarNote) {
                    <span class="text-xs text-[var(--color-text-secondary)]">({{ item.grammarNote }})</span>
                  }
                </li>
              }
            </ul>
          }
        </div>

        <!-- Related Expressions & Usage Note Grid (matches ai-translator-context-es.png) -->
        <div class="grid gap-5 lg:grid-cols-2">
          <ll-card padding="lg">
            <div class="space-y-4">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2.5">
                <span class="inline-flex h-7 w-7 items-center justify-center rounded-lg bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]">
                  <ll-icon name="sparkles" [size]="15" />
                </span>
                <span>{{ 'ai.relatedTitle' | t }}</span>
              </h2>

              @if (res.relatedExpressions.length === 0) {
                <p class="text-xs text-[var(--color-text-secondary)]">{{ 'ai.noRelated' | t }}</p>
              } @else {
                <ul class="space-y-3">
                  @for (expr of res.relatedExpressions; track expr.expression) {
                    <li class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3 flex items-start justify-between gap-3">
                      <div class="min-w-0 space-y-0.5">
                        <div class="flex items-center gap-2">
                          <ll-speak-button [text]="expr.expression" size="xs" />
                          <span class="text-sm font-extrabold text-[var(--color-text-primary)]" lang="es">
                            {{ expr.expression }}
                          </span>
                        </div>
                        <p class="text-xs font-semibold text-[var(--color-text-secondary)] pl-9">
                          {{ expr.translation }}
                        </p>
                        @if (expr.usageHint) {
                          <p class="text-[11px] text-[var(--color-text-secondary)] pl-9">
                            {{ expr.usageHint }}
                          </p>
                        }
                      </div>

                      <button
                        type="button"
                        [disabled]="savedExpressions().has(expr.expression)"
                        (click)="saveExpressionRequested.emit(expr)"
                        class="shrink-0 inline-flex items-center gap-1 rounded-lg px-2.5 py-1 text-[11px] font-bold transition-colors cursor-pointer disabled:opacity-75"
                        [class.bg-[var(--color-success-soft)]]="savedExpressions().has(expr.expression)"
                        [class.text-[var(--color-success-text)]]="savedExpressions().has(expr.expression)"
                        [class.bg-[var(--color-primary-soft)]]="!savedExpressions().has(expr.expression)"
                        [class.text-[var(--color-primary-on-soft)]]="!savedExpressions().has(expr.expression)"
                      >
                        <ll-icon [name]="savedExpressions().has(expr.expression) ? 'check' : 'plus'" [size]="12" />
                        <span>{{ savedExpressions().has(expr.expression) ? ('vocab.savedInDictBadge' | t) : ('vocab.saveToDictBtn' | t) }}</span>
                      </button>
                    </li>
                  }
                </ul>
              }
            </div>
          </ll-card>

          <ll-card padding="lg">
            <div class="space-y-4">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2.5">
                <span class="inline-flex h-7 w-7 items-center justify-center rounded-full bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]">
                  <ll-icon name="info" [size]="15" />
                </span>
                <span>{{ 'ai.usageNoteTitle' | t }}</span>
              </h2>

              <p class="text-sm text-[var(--color-text-primary)] leading-relaxed">
                {{ res.usageNote || ('ai.noUsageNote' | t) }}
              </p>

              @if (res.examples.length > 0) {
                <div class="space-y-2 pt-3 border-t border-[var(--color-border)]">
                  <div class="text-xs font-bold text-[var(--color-text-secondary)] uppercase tracking-wide">
                    {{ 'ai.examplesTitle' | t }}
                  </div>
                  <ul class="space-y-2">
                    @for (ex of res.examples; track ex) {
                      <li class="rounded-xl bg-[var(--color-surface-canvas)] px-3 py-2 text-xs text-[var(--color-text-primary)] leading-relaxed">
                        {{ ex }}
                      </li>
                    }
                  </ul>
                </div>
              }
            </div>
          </ll-card>
        </div>

        }
        <!-- Minimal Metadata & Safety Report Footer (#115) -->
        <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-4 py-3 space-y-3">
          <div class="flex flex-wrap items-center justify-between gap-3 text-xs text-[var(--color-text-secondary)]">
            <div class="flex flex-wrap items-center gap-2">
              <ll-icon name="shield" [size]="14" class="text-[var(--color-primary-on-soft)]" />
              <span>{{ 'ai.euResidencyBadge' | t }}</span>
              <span>·</span>
              <ll-badge tone="neutral">{{ res.provider }} {{ res.model }}</ll-badge>
              <span>{{ res.promptVersion }}</span>
              @if (res.fromIdempotentCache) {
                <ll-badge tone="success">{{ 'ai.cachedBadge' | t }}</ll-badge>
              }
            </div>

            @if (reportSubmitted()) {
              <span class="inline-flex items-center gap-1.5 font-bold text-[var(--color-success-text)]">
                <ll-icon name="check" [size]="14" />
                <span>{{ 'ai.reportSubmitted' | t }}</span>
              </span>
            } @else {
              <button
                type="button"
                (click)="showReportForm.set(!showReportForm())"
                class="inline-flex items-center gap-1.5 font-semibold text-[var(--color-text-secondary)] hover:text-[var(--color-danger)] transition-colors cursor-pointer"
              >
                <ll-icon name="flag" [size]="14" />
                <span>{{ 'ai.reportBtn' | t }}</span>
              </button>
            }
          </div>

          @if (showReportForm() && !reportSubmitted()) {
            <form (submit)="onSubmitReport($event)" class="flex flex-wrap items-center gap-2 pt-2 border-t border-[var(--color-border)]">
              <input
                type="text"
                [value]="reportReason()"
                (input)="onReasonInput($event)"
                [placeholder]="'ai.reportPlaceholder' | t"
                [attr.aria-label]="'ai.reportPlaceholder' | t"
                maxlength="300"
                class="flex-1 min-w-[220px] rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3 py-2 text-xs text-[var(--color-text-primary)] focus:border-[var(--color-primary)] focus:outline-none"
              />
              <ll-button
                type="submit"
                variant="secondary"
                size="sm"
                [disabled]="reportReason().trim().length === 0 || reporting()"
              >
                {{ 'ai.reportSendBtn' | t }}
              </ll-button>
            </form>
          }
        </div>
      </div>
    }
  `,
})
export class TranslatorInsightsPanel {
  readonly result = input<TranslationResultDto | null>(null);
  readonly savedExpressions = input<ReadonlySet<string>>(new Set());
  readonly reporting = input(false);
  readonly reportSubmitted = input(false);

  readonly saveExpressionRequested = output<RelatedExpressionDto>();
  readonly reportRequested = output<string>();

  protected readonly showReportForm = signal(false);
  protected readonly reportReason = signal('');

  protected onReasonInput(event: Event): void {
    this.reportReason.set((event.target as HTMLInputElement).value);
  }

  protected onSubmitReport(event: Event): void {
    event.preventDefault();
    const reason = this.reportReason().trim();
    if (!reason) return;
    this.reportRequested.emit(reason);
    this.reportReason.set('');
    this.showReportForm.set(false);
  }
}
