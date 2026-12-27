import { UiModal } from '../../../shared/ui/confirm-dialog/ui-modal';
import { Component, computed, effect, inject, input, model, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { VocabularyDeckDto } from '../../../core/vocabulary/vocabulary.models';
import { CharPaletteInput } from '../../../shared/ui/char-palette-input/char-palette-input';
import { UiAlert, UiButton, UiField, UiIcon, UiSelect, UiSelectOption } from '../../../shared/ui';

@Component({
  selector: 'll-vocabulary-add-word-modal',
  imports: [
    UiModal,
    CharPaletteInput,
    TranslatePipe,
    UiAlert,
    UiButton,
    UiField,
    UiIcon,
    UiSelect,
  ],
  template: `
    @if (open()) {
      <ll-modal labelledBy="add-word-modal-title" [wide]="true" [busy]="saving()" (dismissed)="close()">
          <!-- Modal Header -->
          <div class="flex items-start justify-between gap-3 border-b border-[var(--color-border)] pb-4">
            <div class="flex items-start gap-3 min-w-0">
              <span class="inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-2xl bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]">
                <ll-icon name="plus" [size]="18" />
              </span>
              <div class="min-w-0 space-y-0.5">
                <h2
                  id="add-word-modal-title"
                  class="text-lg font-extrabold tracking-tight text-[var(--color-text-primary)]"
                >
                  {{ 'vocab.addWordTitle' | t }}
                </h2>
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'vocab.addWordSubtitle' | t }}
                </p>
              </div>
            </div>

            <button
              type="button"
              (click)="close()"
              [disabled]="saving()"
              [attr.aria-label]="'common.close' | t"
              class="inline-flex h-8 w-8 shrink-0 items-center justify-center rounded-xl text-[var(--color-text-secondary)] hover:bg-[var(--color-surface-subtle)] hover:text-[var(--color-text-primary)] transition-colors cursor-pointer disabled:opacity-50"
            >
              <ll-icon name="x" [size]="16" />
            </button>
          </div>

          @if (formError(); as err) {
            <ll-alert tone="error" [message]="err | t" />
          }

          <!-- Form Body -->
          <form (submit)="onSubmit($event)" class="space-y-4" novalidate>
            <div class="grid gap-4 sm:grid-cols-2">
              <ll-char-palette-input
                inputId="vocab-lemma"
                [label]="('vocab.lemmaLabel' | t) + ' *'"
                placeholder="la ciudad / viajar"
                [targetLanguage]="activeLanguage()"
                [value]="lemma()"
                (valueChange)="lemma.set($event)"
              />

              <ll-field fieldId="vocab-translation" [label]="'vocab.translationLabel' | t" [required]="true">
                <input
                  id="vocab-translation"
                  type="text"
                  [value]="translation()"
                  (input)="translation.set($any($event.target).value)"
                  [placeholder]="'vocab.translationPlaceholder' | t"
                  class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2.5 text-sm text-[var(--color-text-primary)] placeholder:text-[var(--color-text-secondary)]/70 focus:border-[var(--color-primary)] focus:ring-2 focus:ring-[var(--color-primary)]/18 focus:outline-none transition-all"
                />
              </ll-field>
            </div>

            <!-- Optional Metadata Fields -->
            <div class="space-y-4 pt-2 border-t border-[var(--color-border)]/70">
              <ll-char-palette-input
                inputId="vocab-example"
                [label]="('vocab.exampleLabel' | t) + ' (' + ('vocab.optionalHint' | t) + ')'"
                placeholder="Madrid es una ciudad increíble."
                [targetLanguage]="activeLanguage()"
                [value]="example()"
                (valueChange)="example.set($event)"
              />

              <div class="grid gap-4 sm:grid-cols-2">
                <ll-field
                  fieldId="vocab-topic"
                  [label]="('admin.exerciseTopic' | t) + ' (' + ('vocab.optionalHint' | t) + ')'"
                >
                  <input
                    id="vocab-topic"
                    type="text"
                    [value]="topic()"
                    (input)="topic.set($any($event.target).value)"
                    [placeholder]="'vocab.topicPlaceholder' | t"
                    class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2 text-sm text-[var(--color-text-primary)] placeholder:text-[var(--color-text-secondary)]/70 focus:border-[var(--color-primary)] focus:ring-2 focus:ring-[var(--color-primary)]/18 focus:outline-none transition-all"
                  />
                </ll-field>

                <ll-field
                  fieldId="vocab-pos"
                  [label]="('vocab.posLabel' | t) + ' (' + ('vocab.optionalHint' | t) + ')'"
                >
                  <ll-select
                    inputId="vocab-pos"
                    [options]="posOptions()"
                    [value]="partOfSpeech()"
                    (valueChange)="partOfSpeech.set($event)"
                    [placeholder]="'vocab.posPlaceholder' | t"
                    [ariaLabel]="'vocab.posLabel' | t"
                  />
                </ll-field>
              </div>

              @if (decks().length > 0) {
                <ll-field
                  fieldId="vocab-deck"
                  [label]="('vocab.deckAssignLabel' | t) + ' (' + ('vocab.optionalHint' | t) + ')'"
                >
                  <ll-select
                    inputId="vocab-deck"
                    [options]="deckOptions()"
                    [value]="selectedDeckId()"
                    (valueChange)="selectedDeckId.set($event)"
                    [ariaLabel]="'vocab.deckAssignLabel' | t"
                  />
                </ll-field>
              }
            </div>

            <!-- Footer Actions -->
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
export class VocabularyAddWordModal {
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly i18n = inject(I18nStore);

  readonly open = model(false);
  readonly activeLanguage = input.required<string>();
  readonly decks = input<readonly VocabularyDeckDto[]>([]);
  readonly defaultDeckId = input<string | null>(null);

  readonly saved = output<void>();

  protected readonly lemma = signal('');
  protected readonly translation = signal('');
  protected readonly example = signal('');
  protected readonly topic = signal('');
  protected readonly partOfSpeech = signal('');
  protected readonly selectedDeckId = signal('');
  protected readonly saving = signal(false);
  protected readonly formError = signal<string | null>(null);

  protected readonly deckOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '', label: this.i18n.translate('vocab.noDeckOption') },
    ...this.decks().map((d) => ({ value: d.id, label: d.title })),
  ]);

  constructor() {
    effect(() => {
      if (this.open()) {
        this.selectedDeckId.set(this.defaultDeckId() ?? '');
      }
    });
  }

  protected readonly posOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '', label: this.i18n.translate('vocab.posPlaceholder') },
    { value: 'noun', label: this.i18n.translate('vocab.posNoun') },
    { value: 'verb', label: this.i18n.translate('vocab.posVerb') },
    { value: 'adjective', label: this.i18n.translate('vocab.posAdjective') },
    { value: 'adverb', label: this.i18n.translate('vocab.posAdverb') },
    { value: 'phrase', label: this.i18n.translate('vocab.posPhrase') },
  ]);

  protected close(): void {
    if (this.saving()) return;
    this.formError.set(null);
    this.open.set(false);
  }

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) return;

    const lemma = this.lemma().trim();
    const translation = this.translation().trim();
    if (!lemma || !translation) {
      this.formError.set('vocab.validationRequired');
      return;
    }

    this.saving.set(true);
    this.formError.set(null);
    try {
      const example = this.example().trim();
      const topic = this.topic().trim();
      const pos = this.partOfSpeech().trim();

      await firstValueFrom(
        this.vocabApi.saveWord({
          targetLanguage: this.activeLanguage(),
          lemma,
          translation,
          example: example || null,
          topic: topic || null,
          partOfSpeech: pos || null,
          sourceType: 'Manual',
          deckId: this.selectedDeckId() || null,
        }),
      );

      this.resetForm();
      this.open.set(false);
      this.saved.emit();
    } catch {
      this.formError.set('common.errorGeneric');
    } finally {
      this.saving.set(false);
    }
  }

  private resetForm(): void {
    this.lemma.set('');
    this.translation.set('');
    this.example.set('');
    this.topic.set('');
    this.partOfSpeech.set('');
    this.formError.set(null);
  }
}
