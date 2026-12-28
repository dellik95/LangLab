import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { form, FormField, validate } from '@angular/forms/signals';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiButton, UiCheckbox, UiField, UiInput } from '../../../shared/ui';
import { parseNumberInput } from '../../../shared/ui/input/number-input';
import {
  AdminAiApiService, ProviderNumberField, providerNumberFields, TranslationRules, TranslationSettings,
} from './admin-ai-api.service';
import { fieldError, TranslationAction, TranslationFeedback } from './translation-form';

type Draft = Omit<TranslationSettings, ProviderNumberField | 'name' | 'policyRevision' | 'updatedAtUtc'> & Record<ProviderNumberField, string>;

function draftKeys(draft: Draft): (keyof Draft)[] {
  return Object.keys(draft) as (keyof Draft)[];
}

function toDraft(provider: TranslationSettings): Draft {
  return {
    enabled: provider.enabled, allowFallback: provider.allowFallback, region: provider.region,
    endpoint: provider.endpoint, languages: provider.languages,
    priority: String(provider.priority), timeoutSeconds: String(provider.timeoutSeconds),
    retryCount: String(provider.retryCount), requestsPerMinute: String(provider.requestsPerMinute),
    monthlyCharacterLimit: String(provider.monthlyCharacterLimit), circuitFailures: String(provider.circuitFailures),
    circuitSeconds: String(provider.circuitSeconds), pricePerMillion: String(provider.pricePerMillion),
  };
}

@Component({
  selector: 'll-translation-provider-form',
  imports: [DatePipe, FormField, TranslatePipe, UiField, UiInput, UiCheckbox, UiButton, TranslationFeedback],
  templateUrl: './translation-provider-form.html',
})
export class TranslationProviderForm {
  readonly provider = input.required<TranslationSettings>();
  readonly rules = input.required<TranslationRules>();
  readonly saved = output<TranslationSettings>();
  readonly tested = output<void>();
  readonly rolledBack = output<void>();
  private readonly api = inject(AdminAiApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly saveAction = new TranslationAction();
  protected readonly testAction = new TranslationAction();
  protected readonly rollbackAction = new TranslationAction();
  protected readonly showHistory = signal(false);
  protected readonly policyHistory = rxResource({
    params: () => this.showHistory() ? this.provider().name : undefined,
    stream: ({ params }) => this.api.translationProviderHistory(params),
  });
  protected readonly fieldError = fieldError;
  protected readonly conflict = computed(() => this.saveAction.problem()?.status === 409);
  protected readonly latest = rxResource({
    params: () => this.conflict() ? this.provider().name : undefined,
    stream: () => this.api.translationProviders(),
  });
  protected readonly current = computed(() => this.latest.hasValue()
    ? this.latest.value().find(item => item.name === this.provider().name) : undefined);
  protected readonly differences = computed(() => {
    const current = this.current();
    if (!current) return [];
    const original = toDraft(this.provider());
    const latest = toDraft(current);
    return draftKeys(latest).filter(key => latest[key] !== original[key]).map(key => ({
      key, value: typeof latest[key] === 'boolean'
        ? this.i18n.translate(latest[key] ? 'translations.enabled' : 'translations.disabled')
        : latest[key],
    }));
  });
  protected readonly managed = computed(() => this.provider().name === this.rules().managedProvider);
  protected readonly numbers = computed(() => providerNumberFields.filter(key => key === 'priority' || !this.managed()));
  private readonly draft = signal<Draft>({
    enabled: false, allowFallback: false, languages: '', endpoint: '', region: '', priority: '',
    timeoutSeconds: '', retryCount: '', requestsPerMinute: '', monthlyCharacterLimit: '',
    circuitFailures: '', circuitSeconds: '', pricePerMillion: '',
  });
  protected readonly fields = form(this.draft, path => {
    for (const key of providerNumberFields) {
      validate(path[key], ({ value }) => {
        if (key !== 'priority' && this.managed()) return null;
        const limits = this.rules()[key];
        if (parseNumberInput(value(), limits) !== null) return null;
        if (limits.decimalPlaces != null &&
            parseNumberInput(value(), { ...limits, decimalPlaces: null }) !== null) {
          return { kind: 'precision', message: this.i18n.translate('translations.precision', { count: limits.decimalPlaces }) };
        }
        const label = limits.integer ? 'common.integerRange' : 'common.numberRange';
        return { kind: 'range', message: this.i18n.translate(label, {
          min: limits.min, max: limits.max ?? Number.MAX_SAFE_INTEGER,
        }) };
      });
    }
    validate(path.languages, ({ value }) => {
      const pattern = new RegExp(this.rules().languagePattern);
      return value().length <= this.rules().languagesMaxLength && value().split(',').every(code =>
        code.trim().length <= this.rules().languageCodeMaxLength && pattern.test(code.trim()))
        ? null : { kind: 'languages', message: this.i18n.translate('translations.invalidLanguages') };
    });
    validate(path.region, ({ value }) => this.managed() || new RegExp(this.rules().regionPattern).test(value())
      ? null : { kind: 'region', message: this.i18n.translate('translations.invalidRegion') });
  });

  private lastSyncedSignature = '';

  constructor() {
    effect(() => {
      const current = this.provider();
      const signature = this.signatureOf(current);
      if (signature !== this.lastSyncedSignature) {
        this.lastSyncedSignature = signature;
        this.fields().reset(toDraft(current));
      }
    });
  }

  private signatureOf(current: TranslationSettings): string {
    return JSON.stringify([
      current.policyRevision ?? '',
      current.updatedAtUtc ?? '',
      current.enabled,
      current.priority,
      current.allowFallback,
      current.endpoint,
      current.region,
      current.languages,
      current.timeoutSeconds,
      current.retryCount,
      current.requestsPerMinute,
      current.monthlyCharacterLimit,
      current.circuitFailures,
      current.circuitSeconds,
      current.pricePerMillion,
    ]);
  }

  protected reconcile(current: TranslationSettings): void {
    const original = toDraft(this.provider());
    const edited = this.draft();
    const changes = Object.fromEntries(draftKeys(edited)
      .filter(key => edited[key] !== original[key]).map(key => [key, edited[key]]));
    this.lastSyncedSignature = this.signatureOf(current);
    this.fields().reset({ ...toDraft(current), ...changes });
    this.saveAction.problem.set(null);
    this.saved.emit(current);
  }

  protected save(): Promise<void> {
    if (this.conflict()) return Promise.resolve();
    const provider = this.provider();
    let payload: TranslationSettings;
    return this.saveAction.send(this.fields, draft => {
      payload = {
        ...provider, enabled: draft.enabled, allowFallback: draft.allowFallback,
        languages: draft.languages.split(',').map(code => code.trim()).join(','),
        endpoint: this.managed() ? provider.endpoint : draft.endpoint.trim(),
        region: this.managed() ? provider.region : draft.region,
      };
      for (const key of this.numbers()) {
        const value = parseNumberInput(draft[key], this.rules()[key]);
        if (value === null) throw new Error('Invalid numeric field');
        payload[key] = value;
      }
      return this.api.saveTranslationProvider(payload, provider);
    }, 'translations.saved', draft => {
      if (this.draft() === draft) this.fields().reset(toDraft(payload));
      this.saved.emit(payload);
    });
  }

  protected async test(): Promise<void> {
    if (await this.testAction.run(() => this.api.testTranslationProvider(this.provider().name), 'translations.tested')) {
      this.tested.emit();
    }
  }

  protected toggleHistory(): void {
    this.showHistory.update(v => !v);
  }

  protected async rollback(targetRevision: string): Promise<void> {
    const rev = this.provider().policyRevision ?? '00000000-0000-0000-0000-000000000000';
    if (await this.rollbackAction.run(
      () => this.api.rollbackTranslationProvider(this.provider().name, rev, targetRevision),
      'translations.rolledBack',
    )) {
      this.policyHistory.reload();
      this.rolledBack.emit();
    }
  }
}
