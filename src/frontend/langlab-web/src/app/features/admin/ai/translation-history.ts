import { DatePipe } from '@angular/common';
import { Component, inject, input, OnInit, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { form, FormField, readonly as readOnly, validate } from '@angular/forms/signals';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiButton, UiConfirmDialog, UiField, UiSelect, UiSelectOption, UiTextarea } from '../../../shared/ui';
import { AdminAiApiService, StoredTranslation } from './admin-ai-api.service';
import { fieldError, textError, TranslationAction, TranslationFeedback } from './translation-form';

export interface TranslationEdit {
  readonly row: StoredTranslation;
  readonly text: string;
  readonly provider: string;
}

@Component({
  selector: 'll-translation-history',
  imports: [DatePipe, FormField, TranslatePipe, TranslationFeedback, UiButton, UiConfirmDialog, UiField, UiSelect, UiTextarea],
  templateUrl: './translation-history.html',
})
export class TranslationHistory implements OnInit {
  readonly edit = input.required<TranslationEdit>();
  readonly current = input<StoredTranslation>();
  readonly refresh = output<void>();
  readonly reconcile = output<StoredTranslation>();
  readonly providers = input.required<readonly UiSelectOption[]>();
  readonly maxLength = input.required<number>();
  readonly changed = output<{ id: string; deleted: boolean }>();
  private readonly api = inject(AdminAiApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly confirming = signal(false);
  protected readonly action = new TranslationAction();
  readonly saving = this.action.pending.asReadonly();
  protected readonly fieldError = fieldError;
  protected readonly history = rxResource({
    params: () => this.edit().row.id,
    stream: ({ params }) => this.api.translationHistory(params),
  });
  private readonly draft = signal({ text: '', provider: '' });
  protected readonly fields = form(this.draft, path => {
    readOnly(path.text, () => this.action.pending());
    readOnly(path.provider, () => this.action.pending());
    validate(path.text, ({ value }) => textError(value(), this.maxLength(),
      this.i18n.translate('translations.textLength', { max: this.maxLength() })));
  });

  ngOnInit(): void {
    const { text, provider } = this.edit();
    this.fields().reset({ text, provider });
  }

  snapshot(): TranslationEdit {
    return { row: this.edit().row, ...this.draft() };
  }

  protected save(): Promise<void> {
    const row = this.edit().row;
    return this.action.send(this.fields,
      draft => this.api.changeTranslation(row, 'edit', draft.text, draft.provider),
      'translations.saved', () => this.changed.emit({ id: row.id, deleted: false }));
  }

  protected async change(kind: 'regenerate' | 'invalidate'): Promise<void> {
    const row = this.edit().row;
    const draft = this.draft();
    this.confirming.set(false);
    const ok = await this.action.run(() => this.api.changeTranslation(row, kind, draft.text, draft.provider),
      'translations.saved');
    if (ok) this.changed.emit({ id: row.id, deleted: kind === 'invalidate' });
  }
}
