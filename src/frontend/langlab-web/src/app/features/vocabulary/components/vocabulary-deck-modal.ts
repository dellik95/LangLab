import { Component, effect, inject, input, model, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { VocabularyDeckColor, VocabularyDeckDto } from '../../../core/vocabulary/vocabulary.models';
import { UiAlert, UiButton, UiField, UiIcon, UiModal } from '../../../shared/ui';
import { VOCAB_DECK_COLORS, VOCAB_DECK_ICONS, deckIconName } from './vocabulary-deck-styles';

@Component({
  selector: 'll-vocabulary-deck-modal',
  imports: [TranslatePipe, UiAlert, UiButton, UiField, UiIcon, UiModal],
  template: `
    @if (open()) {
      <ll-modal labelledBy="vocab-deck-modal-title" [busy]="saving()" (dismissed)="close()">
        <div class="flex items-start justify-between gap-3 border-b border-[var(--color-border)] pb-4">
          <div class="flex items-start gap-3">
            <span class="inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-2xl bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]">
              <ll-icon [name]="deckIconName(icon())" [size]="18" />
            </span>
            <div>
              <h2 id="vocab-deck-modal-title" class="text-lg font-extrabold text-[var(--color-text-primary)]">
                {{ (editingDeck() ? 'vocab.editDeckTitle' : 'vocab.createDeckTitle') | t }}
              </h2>
              <p class="text-xs text-[var(--color-text-secondary)]">
                {{ 'vocab.deckModalSubtitle' | t }}
              </p>
            </div>
          </div>

          <button
            type="button"
            (click)="close()"
            [disabled]="saving()"
            [attr.aria-label]="'common.close' | t"
            class="inline-flex h-8 w-8 items-center justify-center rounded-xl text-[var(--color-text-secondary)] hover:bg-[var(--color-surface-subtle)] cursor-pointer"
          >
            <ll-icon name="x" [size]="16" />
          </button>
        </div>

        @if (formError(); as err) {
          <ll-alert tone="error" [message]="err | t" />
        }

        <form (submit)="onSubmit($event)" class="space-y-4" novalidate>
          <ll-field fieldId="deck-title" [label]="'vocab.deckTitleLabel' | t" [required]="true">
            <input
              id="deck-title"
              type="text"
              maxlength="120"
              [value]="title()"
              (input)="title.set($any($event.target).value)"
              [placeholder]="'vocab.deckTitlePlaceholder' | t"
              class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2.5 text-sm text-[var(--color-text-primary)] focus:border-[var(--color-primary)] focus:ring-2 focus:ring-[var(--color-primary)]/18 focus:outline-none"
            />
          </ll-field>

          <ll-field fieldId="deck-desc" [label]="('vocab.deckDescLabel' | t) + ' (' + ('vocab.optionalHint' | t) + ')'">
            <input
              id="deck-desc"
              type="text"
              maxlength="400"
              [value]="description()"
              (input)="description.set($any($event.target).value)"
              [placeholder]="'vocab.deckDescPlaceholder' | t"
              class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2.5 text-sm text-[var(--color-text-primary)] focus:border-[var(--color-primary)] focus:ring-2 focus:ring-[var(--color-primary)]/18 focus:outline-none"
            />
          </ll-field>

          <div class="space-y-2">
            <span class="block text-xs font-bold text-[var(--color-text-secondary)]">
              {{ 'vocab.deckColorLabel' | t }}
            </span>
            <div class="flex flex-wrap items-center gap-2">
              @for (swatch of colors; track swatch.value) {
                <button
                  type="button"
                  (click)="color.set(swatch.value)"
                  [attr.aria-pressed]="color() === swatch.value"
                  [attr.aria-label]="swatch.value"
                  class="h-8 w-8 rounded-full flex items-center justify-center border-2 transition-transform cursor-pointer"
                  [class.border-[var(--color-text-primary)]]="color() === swatch.value"
                  [class.scale-110]="color() === swatch.value"
                  [class.border-transparent]="color() !== swatch.value"
                >
                  <span class="h-5 w-5 rounded-full" [class]="swatch.dotClass"></span>
                </button>
              }
            </div>
          </div>

          <div class="space-y-2">
            <span class="block text-xs font-bold text-[var(--color-text-secondary)]">
              {{ 'vocab.deckIconLabel' | t }}
            </span>
            <div class="grid grid-cols-6 gap-2">
              @for (ic of icons; track ic) {
                <button
                  type="button"
                  (click)="icon.set(ic)"
                  [attr.aria-pressed]="icon() === ic"
                  [attr.aria-label]="ic"
                  class="h-9 rounded-xl border flex items-center justify-center transition-colors cursor-pointer"
                  [class.border-[var(--color-primary)]]="icon() === ic"
                  [class.bg-[var(--color-primary-soft)]]="icon() === ic"
                  [class.text-[var(--color-primary-on-soft)]]="icon() === ic"
                  [class.border-[var(--color-border)]]="icon() !== ic"
                  [class.text-[var(--color-text-secondary)]]="icon() !== ic"
                >
                  <ll-icon [name]="ic" [size]="16" />
                </button>
              }
            </div>
          </div>

          <div class="flex items-center justify-end gap-3 pt-3 border-t border-[var(--color-border)]">
            <ll-button variant="secondary" [disabled]="saving()" (clicked)="close()">
              {{ 'common.cancel' | t }}
            </ll-button>
            <ll-button type="submit" [loading]="saving()">
              <ll-icon name="check" [size]="15" />
              <span>{{ 'common.save' | t }}</span>
            </ll-button>
          </div>
        </form>
      </ll-modal>
    }
  `,
})
export class VocabularyDeckModal {
  private readonly vocabApi = inject(VocabularyApiService);

  readonly open = model(false);
  readonly activeLanguage = input.required<string>();
  readonly editingDeck = input<VocabularyDeckDto | null>(null);
  readonly initialWordIds = input<readonly string[]>([]);

  readonly saved = output<VocabularyDeckDto>();

  protected readonly colors = VOCAB_DECK_COLORS;
  protected readonly icons = VOCAB_DECK_ICONS;
  protected readonly deckIconName = deckIconName;

  protected readonly title = signal('');
  protected readonly description = signal('');
  protected readonly icon = signal('book-open');
  protected readonly color = signal<VocabularyDeckColor>('primary');
  protected readonly saving = signal(false);
  protected readonly formError = signal<string | null>(null);

  constructor() {
    effect(() => {
      if (!this.open()) return;
      const deck = this.editingDeck();
      this.title.set(deck?.title ?? '');
      this.description.set(deck?.description ?? '');
      this.icon.set(deck?.icon ?? 'book-open');
      this.color.set(deck?.color ?? 'primary');
      this.formError.set(null);
    });
  }

  protected close(): void {
    if (this.saving()) return;
    this.open.set(false);
  }

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) return;

    const trimmedTitle = this.title().trim();
    if (!trimmedTitle) {
      this.formError.set('vocab.deckTitleRequired');
      return;
    }

    this.saving.set(true);
    this.formError.set(null);
    try {
      const existing = this.editingDeck();
      const result = existing
        ? await firstValueFrom(
            this.vocabApi.updateDeck(existing.id, {
              title: trimmedTitle,
              description: this.description().trim(),
              icon: this.icon(),
              color: this.color(),
            }),
          )
        : await firstValueFrom(
            this.vocabApi.createDeck({
              title: trimmedTitle,
              description: this.description().trim(),
              icon: this.icon(),
              color: this.color(),
              targetLanguage: this.activeLanguage(),
              wordIds: this.initialWordIds().length > 0 ? this.initialWordIds() : null,
            }),
          );
      this.open.set(false);
      this.saved.emit(result);
    } catch {
      this.formError.set('common.errorGeneric');
    } finally {
      this.saving.set(false);
    }
  }
}
