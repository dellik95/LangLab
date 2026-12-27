import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom, forkJoin } from 'rxjs';
import { normalizeHttpError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiCheckbox,
  UiField,
  UiSelect,
  type UiSelectOption,
} from '../../../shared/ui';
import { AdminAiApiService, TranslationRoutePreview, TranslationSettings } from './admin-ai-api.service';
import { StandardTranslationForm } from './standard-translation-form';
import { TranslationProviderForm } from './translation-provider-form';
import { TranslationSearch } from './translation-search';

function byPriority(left: TranslationSettings, right: TranslationSettings): number {
  return left.priority - right.priority || left.name.localeCompare(right.name);
}

@Component({
  selector: 'll-translation-management',
  imports: [
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiCheckbox,
    UiField,
    UiSelect,
    StandardTranslationForm,
    TranslationProviderForm,
    TranslationSearch,
  ],
  templateUrl: './translation-management.html',
})
export class TranslationManagement {
  private readonly api = inject(AdminAiApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly registry = inject(LanguageRegistryStore);
  protected readonly settings = rxResource({
    stream: () => forkJoin({ rules: this.api.translationRules(), providers: this.api.translationProviders() }),
  });
  protected readonly usage = rxResource({ stream: () => this.api.translationUsage() });
  protected readonly providers = linkedSignal(() =>
    this.settings.hasValue() ? [...this.settings.value().providers].sort(byPriority) : []);
  protected readonly providerNames = computed(() => this.providers().map(item => item.name));
  protected readonly settingsError = computed(() =>
    this.settings.error() ? normalizeHttpError(this.settings.error()) : null);
  protected readonly usageError = computed(() => this.usage.error() ? normalizeHttpError(this.usage.error()) : null);

  protected readonly languageOptions = computed<readonly UiSelectOption[]>(() => {
    const map = new Map<string, UiSelectOption>();
    for (const opt of this.registry.languageOptions()) {
      map.set(opt.value, opt);
    }
    for (const locale of this.registry.instructionLocales()) {
      if (!map.has(locale)) {
        const name = new Intl.DisplayNames([this.i18n.intlLocale()], { type: 'language' }).of(locale) ?? locale;
        map.set(locale, { value: locale, label: `${name} (${locale})` });
      }
    }
    return [...map.values()];
  });

  protected readonly operationOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'plain', label: 'plain' },
    { value: 'contextual', label: 'contextual' },
    { value: 'explain', label: 'explain' },
  ]);

  protected readonly previewSource = signal('es');
  protected readonly previewTarget = signal('uk');
  protected readonly previewOperation = signal<'plain' | 'contextual' | 'explain'>('plain');
  protected readonly previewGuest = signal(false);
  protected readonly previewLoading = signal(false);
  protected readonly previewResult = signal<TranslationRoutePreview | null>(null);
  protected readonly previewError = signal<string | null>(null);

  protected onPreviewSourceChange(next: string): void {
    const prev = this.previewSource();
    this.previewSource.set(next);
    if (next === this.previewTarget()) {
      const fallback = this.languageOptions().find((opt) => opt.value !== next)?.value ?? prev;
      this.previewTarget.set(fallback);
    }
    this.previewResult.set(null);
  }

  protected onPreviewTargetChange(next: string): void {
    const prev = this.previewTarget();
    this.previewTarget.set(next);
    if (next === this.previewSource()) {
      const fallback = this.languageOptions().find((opt) => opt.value !== next)?.value ?? prev;
      this.previewSource.set(fallback);
    }
    this.previewResult.set(null);
  }

  protected onPreviewOperationChange(next: string): void {
    if (next === 'plain' || next === 'contextual' || next === 'explain') {
      this.previewOperation.set(next);
      this.previewResult.set(null);
    }
  }

  protected updateProvider(provider: TranslationSettings): void {
    this.providers.update(rows => rows.map(row => row.name === provider.name ? provider : row).sort(byPriority));
    this.previewResult.set(null);
  }

  protected reloadProviders(): void {
    this.settings.reload();
    this.previewResult.set(null);
  }

  protected async runRoutePreview(): Promise<void> {
    if (this.previewSource() === this.previewTarget()) {
      return;
    }
    this.previewLoading.set(true);
    this.previewError.set(null);
    try {
      const result = await firstValueFrom(this.api.previewTranslationRoute({
        sourceLanguage: this.previewSource(),
        targetLanguage: this.previewTarget(),
        operation: this.previewOperation(),
        isGuest: this.previewGuest(),
      }));
      this.previewResult.set(result);
    } catch (error: unknown) {
      this.previewError.set(normalizeHttpError(error).detail || 'translations.failed');
    } finally {
      this.previewLoading.set(false);
    }
  }

  protected retry(): void {
    if (this.settings.error()) this.settings.reload();
    if (this.registry.failed()) this.registry.reload();
  }
}
