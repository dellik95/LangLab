import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe } from '@angular/common';
import { inject, Component, input, output } from '@angular/core';
import { TranslationHistoryItemDto } from '../../../core/ai/ai.models';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge, UiCard, UiIcon, UiStateBox } from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';

@Component({
  selector: 'll-translator-history-list',
  host: { class: 'block' },
  imports: [DatePipe, TranslatePipe, UiBadge, UiCard, UiIcon, UiSpeakButton, UiStateBox],
  template: `
    @if (loading()) {
      <ll-state-box kind="loading" [title]="'common.loading' | t" />
    } @else if (items().length === 0) {
      <ll-state-box
        kind="empty"
        [title]="'ai.historyEmptyTitle' | t"
        [description]="'ai.historyEmptyDesc' | t"
      />
    } @else {
      <div class="space-y-4">
        @for (item of items(); track item.id) {
          <ll-card padding="md">
            <div class="flex flex-wrap items-start justify-between gap-4">
              <div class="min-w-0 flex-1 space-y-2">
                <div class="flex flex-wrap items-center gap-2 text-xs">
                  <ll-badge tone="primary">
                    {{ item.sourceLanguage.toUpperCase() }} → {{ item.targetLanguage.toUpperCase() }}
                  </ll-badge>
                  <ll-badge tone="neutral">{{ item.levelCode }}</ll-badge>
                  <span class="text-[var(--color-text-secondary)]">
                    {{ item.createdAtUtc | date : 'short' : undefined : formatLocale() }}
                  </span>
                </div>

                <p class="text-sm text-[var(--color-text-secondary)]" [attr.lang]="item.sourceLanguage">
                  {{ item.sourceText }}
                </p>

                <div class="flex items-start gap-2">
                  @if (item.targetLanguage === 'es') {
                    <ll-speak-button [text]="item.translatedText" size="xs" />
                  }
                  <p class="text-sm font-extrabold text-[var(--color-text-primary)]" [attr.lang]="item.targetLanguage">
                    {{ item.translatedText }}
                  </p>
                </div>
              </div>

              <div class="flex items-center gap-2 shrink-0">
                <button
                  type="button"
                  (click)="loadRequested.emit(item)"
                  class="rounded-lg border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3 py-1.5 text-xs font-bold text-[var(--color-primary-on-soft)] hover:border-[var(--color-primary)] cursor-pointer"
                >
                  {{ 'ai.openHistoryBtn' | t }}
                </button>
                <button
                  type="button"
                  (click)="deleteRequested.emit(item.id)"
                  [attr.aria-label]="'common.delete' | t"
                  class="inline-flex h-8 w-8 items-center justify-center rounded-lg border border-[var(--color-border)] bg-[var(--color-surface-canvas)] text-[var(--color-text-secondary)] hover:text-[var(--color-danger)] hover:border-[var(--color-danger)] cursor-pointer"
                >
                  <ll-icon name="trash" [size]="15" />
                </button>
              </div>
            </div>
          </ll-card>
        }
      </div>
    }
  `,
})
export class TranslatorHistoryList {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  readonly items = input<readonly TranslationHistoryItemDto[]>([]);
  readonly loading = input(false);
  readonly loadRequested = output<TranslationHistoryItemDto>();
  readonly deleteRequested = output<string>();
}
