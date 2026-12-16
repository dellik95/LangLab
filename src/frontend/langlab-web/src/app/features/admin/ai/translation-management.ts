import { Component, computed, inject, linkedSignal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { forkJoin } from 'rxjs';
import { normalizeHttpError } from '../../../core/api/api-error.model';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { UiAlert, UiButton, UiCard } from '../../../shared/ui';
import { AdminAiApiService, TranslationSettings } from './admin-ai-api.service';
import { StandardTranslationForm } from './standard-translation-form';
import { TranslationProviderForm } from './translation-provider-form';
import { TranslationSearch } from './translation-search';

function byPriority(left: TranslationSettings, right: TranslationSettings): number {
  return left.priority - right.priority || left.name.localeCompare(right.name);
}

@Component({
  selector: 'll-translation-management',
  imports: [TranslatePipe, UiAlert, UiButton, UiCard, StandardTranslationForm, TranslationProviderForm, TranslationSearch],
  templateUrl: './translation-management.html',
})
export class TranslationManagement {
  private readonly api = inject(AdminAiApiService);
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

  protected updateProvider(provider: TranslationSettings): void {
    this.providers.update(rows => rows.map(row => row.name === provider.name ? provider : row).sort(byPriority));
  }

  protected retry(): void {
    if (this.settings.error()) this.settings.reload();
    if (this.registry.failed()) this.registry.reload();
  }
}
