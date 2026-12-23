import { Component, computed, inject, input, signal, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { form, FormField, submit, validate } from '@angular/forms/signals';
import { normalizeHttpError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiButton, UiDataTable, UiField, UiIcon, UiInput, UiModal, UiSelect } from '../../../shared/ui';
import { AdminAiApiService, StoredTranslation, TranslationRules } from './admin-ai-api.service';
import { fieldError } from './translation-form';
import { TranslationEdit, TranslationHistory } from './translation-history';

@Component({
  selector: 'll-translation-search',
  imports: [FormField, TranslatePipe, TranslationHistory, UiAlert, UiButton, UiDataTable, UiField, UiIcon, UiInput, UiModal, UiSelect],
  templateUrl: './translation-search.html',
})
export class TranslationSearch {
  readonly rules = input.required<TranslationRules>();
  readonly providers = input.required<readonly string[]>();
  private readonly api = inject(AdminAiApiService);
  private readonly i18n = inject(I18nStore);
  private readonly drafts = new Map<string, TranslationEdit>();
  protected readonly selected = signal<TranslationEdit | null>(null);
  private readonly editor = viewChild(TranslationHistory);
  protected readonly saving = computed(() => this.editor()?.saving() ?? false);
  protected readonly current = computed(() => this.results.hasValue()
    ? this.results.value().items.find(item => item.id === this.selected()?.row.id) : undefined);
  protected readonly fieldError = fieldError;
  protected readonly textFilters = ['q', 'source', 'target', 'provider'] as const;
  protected readonly selectFilters = ['contentType', 'type', 'sort'] as const;
  protected readonly providerOptions = computed(() => [
    { value: '', label: this.i18n.translate('translations.byPriority') },
    ...this.providers().map(value => ({ value, label: value })),
  ]);
  protected readonly options = computed(() => ({
    contentType: this.choices(this.rules().contentTypes),
    type: this.choices(this.rules().accessTypes),
    sort: this.choices(this.rules().sortOptions, 'newest'),
  }));
  private readonly filters = signal({
    q: '', source: '', target: '', provider: '', type: '', contentType: '', sort: '', from: '', until: '',
  });
  protected readonly fields = form(this.filters, path => {
    validate(path.until, ({ value, valueOf }) => !value() || !valueOf(path.from) || value() > valueOf(path.from)
      ? null : { kind: 'range', message: this.i18n.translate('translations.dates') });
  });
  private readonly query = signal<{ page: number; filters: Record<string, string> }>({ page: 1, filters: {} });
  protected readonly page = computed(() => this.query().page);
  protected readonly results = rxResource({
    params: this.query,
    stream: ({ params }) => this.api.listTranslations({ ...params.filters, page: params.page }),
  });
  protected readonly totalPages = computed(() => this.results.hasValue()
    ? Math.ceil(this.results.value().count / this.rules().pageSize) : 0);
  protected readonly error = computed(() => this.results.error() ? normalizeHttpError(this.results.error()) : null);
  protected readonly notice = signal('');

  private choices(codes: readonly string[], initial = 'all') {
    return ['', ...codes].map(value => {
      const key = 'translations.filter_' + (value || initial);
      const label = this.i18n.translate(key);
      return { value, label: label === key ? value : label };
    });
  }

  private preserveDraft(): void {
    const draft = this.editor()?.snapshot();
    if (draft && (draft.text !== draft.row.translatedText || draft.provider)) {
      this.drafts.set(draft.row.id, draft);
    } else if (draft) {
      this.drafts.delete(draft.row.id);
    }
  }

  protected reconcile(row: StoredTranslation): void {
    const draft = this.editor()?.snapshot();
    if (draft && draft.row.id === row.id) this.selected.set({ ...draft, row });
  }

  protected search(): void {
    if (this.saving()) return;
    void submit(this.fields, {
      onInvalid: fields => fields().errorSummary()[0]?.fieldTree().focusBoundControl(),
      action: async fields => {
        const filters = Object.fromEntries(Object.entries(fields().value()).map(([key, text]) =>
          [key, text.trim()] as const).filter(([, text]) => !!text));
        this.preserveDraft();
        this.selected.set(null);
        this.notice.set('');
        this.query.set({ page: 1, filters });
      },
    });
  }

  protected goTo(page: number): void {
    if (page < 1 || this.results.isLoading() || this.saving()) return;
    if (this.selected()) this.preserveDraft();
    this.selected.set(null);
    this.query.update(query => ({ ...query, page }));
  }

  protected closeSelected(): void {
    if (this.saving()) return;
    this.preserveDraft();
    this.selected.set(null);
  }

  protected select(row: StoredTranslation): void {
    if (this.saving() || this.selected()?.row.id === row.id) return;
    this.preserveDraft();
    this.notice.set('');
    this.selected.set(this.drafts.get(row.id) ?? { row, text: row.translatedText, provider: '' });
  }

  protected changed({ id, deleted }: { id: string; deleted: boolean }): void {
    this.drafts.delete(id);
    this.selected.set(null);
    this.notice.set(deleted ? 'translations.deleted' : 'translations.saved');
    this.fields.q().focusBoundControl();
    if (deleted && this.results.hasValue() && this.results.value().items.length === 1 && this.page() > 1) {
      this.goTo(this.page() - 1);
    } else {
      this.reload();
    }
  }

  reload(): void {
    this.results.reload();
  }
}
