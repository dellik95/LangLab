import { Component, computed, inject, input, OnInit, output, signal } from '@angular/core';
import { form, FormField, validate } from '@angular/forms/signals';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { UiButton, UiField, UiIcon, UiModal, UiSelect, UiTextarea } from '../../../shared/ui';
import { AdminAiApiService, TranslationRules } from './admin-ai-api.service';
import { fieldError, textError, TranslationAction, TranslationFeedback } from './translation-form';

@Component({
  selector: 'll-standard-translation-form',
  imports: [FormField, TranslatePipe, UiButton, UiField, UiIcon, UiModal, UiSelect, UiTextarea, TranslationFeedback],
  template: `
    <div class="flex flex-wrap items-center justify-between gap-2">
      <span class="font-semibold">{{ 'translations.addTitle' | t }}</span>
      <ll-button variant="primary" size="sm" (clicked)="open.set(true)">
        <ll-icon name="plus" [size]="14" />
        {{ 'translations.add' | t }}
      </ll-button>
    </div>

    @if (open()) {
      <ll-modal labelledBy="add-standard-translation-title" size="2xl" [busy]="action.pending()" (dismissed)="open.set(false)">
        <form novalidate (submit)="$event.preventDefault(); add()" class="space-y-4">
          <div class="flex items-center justify-between gap-2">
            <h2 id="add-standard-translation-title" class="text-lg font-extrabold text-[var(--color-text-primary)]">
              {{ 'translations.addTitle' | t }}
            </h2>
            <ll-button variant="ghost" size="sm" [disabled]="action.pending()" (clicked)="open.set(false)">
              <ll-icon name="x" [size]="15" />
              {{ 'common.close' | t }}
            </ll-button>
          </div>
          <div class="grid gap-3 sm:grid-cols-2">
            @for (key of textFields; track key) {
              <ll-field [fieldId]="'standard-' + key" [label]="('translations.' + key) | t" [errorMessage]="fieldError(fields[key])">
                <ll-textarea [formField]="fields[key]" />
              </ll-field>
            }
            @for (key of selectors; track key) {
              <ll-field [fieldId]="'standard-' + key" [label]="('translations.' + key) | t" [errorMessage]="fieldError(fields[key])">
                <ll-select [formField]="fields[key]" [options]="choices()[key]" />
              </ll-field>
            }
          </div>
          <ll-translation-feedback [action]="action" />
          <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
            <ll-button variant="secondary" [disabled]="action.pending()" (clicked)="open.set(false)">
              {{ 'common.cancel' | t }}
            </ll-button>
            <ll-button type="submit" [loading]="action.pending()">{{ 'translations.add' | t }}</ll-button>
          </div>
        </form>
      </ll-modal>
    }
  `,
})
export class StandardTranslationForm implements OnInit {
  protected readonly open = signal(false);
  readonly rules = input.required<TranslationRules>();
  readonly saved = output<void>();
  private readonly api = inject(AdminAiApiService);
  private readonly i18n = inject(I18nStore);
  private readonly registry = inject(LanguageRegistryStore);
  protected readonly textFields = ['text', 'translation'] as const;
  protected readonly selectors = ['sourceLanguage', 'targetLanguage', 'instructionLocale', 'levelCode'] as const;
  protected readonly fieldError = fieldError;
  protected readonly action = new TranslationAction();
  protected readonly choices = computed(() => {
    const locales = this.registry.instructionLocales().map(value => ({ value, label: value }));
    const languages = [...this.registry.languageOptions()];
    for (const locale of locales) {
      if (!languages.some(item => item.value === locale.value)) languages.push(locale);
    }
    return { sourceLanguage: languages, targetLanguage: languages,
      instructionLocale: locales, levelCode: this.registry.levelOptions() };
  });
  private readonly draft = signal({
    text: '', translation: '', sourceLanguage: '', targetLanguage: '', instructionLocale: '', levelCode: '',
  });
  protected readonly fields = form(this.draft, path => {
    for (const key of this.textFields) {
      validate(path[key], ({ value }) => {
        const max = key === 'text' ? this.rules().textMaxLength : this.rules().translationMaxLength;
        return textError(value(), max, this.i18n.translate('translations.textLength', { max }));
      });
    }
    for (const key of this.selectors) {
      validate(path[key], ({ value }) => this.choices()[key].some(choice => choice.value === value())
        ? null : { kind: 'choice', message: this.i18n.translate('translations.invalid') });
    }
    validate(path.targetLanguage, ({ value, valueOf }) => value() !== valueOf(path.sourceLanguage)
      ? null : { kind: 'languagePair', message: this.i18n.translate('translations.same') });
  });

  ngOnInit(): void {
    const locale = this.i18n.locale();
    const sourceLanguage = this.registry.defaultLanguage()?.code ?? '';
    this.fields().reset({
      ...this.draft(), sourceLanguage, instructionLocale: locale, levelCode: this.registry.levels()[0] ?? '',
      targetLanguage: sourceLanguage !== locale ? locale : this.registry.instructionLocales().find(code => code !== locale) ?? '',
    });
  }

  protected add(): Promise<void> {
    return this.action.send(this.fields, draft => this.api.addStandardTranslation(draft), 'translations.added', draft => {
      if (this.draft() === draft) this.fields().reset({ ...draft, text: '', translation: '' });
      this.saved.emit();
    });
  }
}
