import { Component, computed, ElementRef, inject, input, output } from '@angular/core';
import { Router } from '@angular/router';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ENTITLEMENT_KEYS, SessionStore } from '../../../core/session/session.store';
import { LexemeLookupDto } from '../../../core/vocabulary/word-lookup.service';
import { UiBadge } from '../badge/ui-badge';
import { UiIcon } from '../icon/ui-icon';
import { UiSpeakButton } from '../speak-button/ui-speak-button';

@Component({
  selector: 'll-word-popover',
  host: {
    class: 'block',
    '(document:keydown.escape)': 'onEscape()',
    '(document:mousedown)': 'onDocumentClick($event)',
  },
  imports: [TranslatePipe, UiBadge, UiIcon, UiSpeakButton],
  template: `
    <div
      role="dialog"
      [attr.aria-label]="('ux.wordPopoverTitle' | t) + ': ' + term()"
      class="w-[min(312px,calc(100vw-24px))] rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 shadow-2xl text-left space-y-3"
    >
      <div class="flex items-start justify-between gap-2">
        <div class="min-w-0 space-y-0.5">
          <div class="flex items-center gap-2">
            <ll-speak-button [text]="result()?.lemma || term()" [lang]="targetLanguage()" size="xs" />
            <span class="text-sm font-extrabold text-[var(--color-text-primary)] truncate" [attr.lang]="result()?.targetLanguage || targetLanguage()">
              {{ result()?.lemma || term() }}
            </span>
          </div>
          @if (result()?.pronunciationIpa; as ipa) {
            <div class="text-[11px] text-[var(--color-text-secondary)] pl-8">{{ ipa }}</div>
          }
        </div>

        <button
          type="button"
          (click)="closed.emit()"
          [attr.aria-label]="'common.close' | t"
          class="inline-flex h-6 w-6 items-center justify-center rounded-lg text-[var(--color-text-secondary)] hover:bg-[var(--color-surface-subtle)] hover:text-[var(--color-text-primary)] cursor-pointer shrink-0"
        >
          <ll-icon name="x" [size]="14" />
        </button>
      </div>

      @if (loading()) {
        <div class="flex items-center gap-2 py-2 text-xs text-[var(--color-text-secondary)]">
          <span class="inline-block h-3.5 w-3.5 rounded-full border-2 border-[var(--color-primary)] border-t-transparent animate-spin" aria-hidden="true"></span>
          <span>{{ 'ux.lookingUpWord' | t }}</span>
        </div>
      } @else if (error()) {
        <p class="text-xs text-[var(--color-danger)]">{{ 'common.errorGeneric' | t }}</p>
      } @else if (result(); as res) {
        <div class="space-y-2">
          <div class="flex flex-wrap items-center gap-1.5">
            @if (res.levelCode) {
              <ll-badge tone="primary">{{ res.levelCode }}</ll-badge>
            }
            @if (res.partOfSpeech) {
              <ll-badge tone="neutral">{{ res.partOfSpeech }}</ll-badge>
            }
            @if (res.source === 'AiLive' || res.source === 'AiCached') {
              <ll-badge tone="warm">AI</ll-badge>
            }
          </div>

          <p class="text-sm font-bold text-[var(--color-text-primary)] break-words leading-snug">
            {{ res.translation }}
          </p>

          @if (res.grammarNote) {
            <p class="text-xs text-[var(--color-text-secondary)] break-words leading-relaxed">
              {{ res.grammarNote }}
            </p>
          }

          <div class="pt-2.5 border-t border-[var(--color-border)] flex flex-wrap items-center justify-between gap-2">
            <button
              type="button"
              [disabled]="saving() || !!res.savedUserWordId"
              (click)="saveRequested.emit(res)"
              class="inline-flex items-center gap-1.5 rounded-xl px-3 py-1.5 text-xs font-bold transition-colors cursor-pointer disabled:opacity-75"
              [class.bg-[var(--color-success-soft)]]="!!res.savedUserWordId"
              [class.text-[var(--color-success-text)]]="!!res.savedUserWordId"
              [class.bg-[var(--color-primary)]]="!res.savedUserWordId"
              [class.text-white]="!res.savedUserWordId"
            >
              <ll-icon [name]="res.savedUserWordId ? 'check' : 'plus'" [size]="13" />
              <span>
                {{ res.savedUserWordId ? ('vocab.savedInDictBadge' | t) : ('vocab.saveToDictBtn' | t) }}
              </span>
            </button>

            @if (canOpenTranslator()) {
              <button
                type="button"
                (click)="onOpenInTranslator()"
                class="inline-flex items-center gap-1 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-2.5 py-1.5 text-xs font-semibold text-[var(--color-text-secondary)] hover:border-[var(--color-primary)] hover:text-[var(--color-primary)] transition-colors cursor-pointer"
              >
                <ll-icon name="globe" [size]="12" />
                <span>{{ 'ux.openInTranslatorMenu' | t }}</span>
              </button>
            }
          </div>
        </div>
      }
    </div>
  `,
})
export class UiWordPopover {
  private readonly hostRef = inject(ElementRef<HTMLElement>);
  private readonly router = inject(Router, { optional: true });
  private readonly sessionStore = inject(SessionStore);
  private readonly i18n = inject(I18nStore);

  readonly term = input.required<string>();
  readonly targetLanguage = input('es');
  readonly loading = input(false);
  readonly saving = input(false);
  readonly error = input(false);
  readonly result = input<LexemeLookupDto | null>(null);

  readonly saveRequested = output<LexemeLookupDto>();
  readonly closed = output<void>();

  protected readonly canOpenTranslator = computed(
    () => Boolean(this.router) && this.sessionStore.hasEntitlement(ENTITLEMENT_KEYS.aiTranslator),
  );

  protected onOpenInTranslator(): void {
    if (!this.router) return;
    const text = (this.result()?.lemma || this.term()).trim();
    const uiLang = this.i18n.locale() === 'en' ? 'en' : 'uk';
    const from = this.targetLanguage().split('-')[0] || 'es';
    const to = from === uiLang ? 'es' : uiLang;
    this.closed.emit();
    void this.router.navigate(['/app/ai-translator'], {
      queryParams: { text, from, to },
    });
  }

  protected onEscape(): void {
    this.closed.emit();
  }

  protected onDocumentClick(event: MouseEvent): void {
    const target = event.target as Node | null;
    if (target && !this.hostRef.nativeElement.contains(target)) {
      this.closed.emit();
    }
  }
}
